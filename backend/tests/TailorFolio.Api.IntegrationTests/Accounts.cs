using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Api.IntegrationTests;

[CollectionDefinition("Account lifecycle", DisableParallelization = true)]
public sealed class AccountLifecycle;

[Collection("Account lifecycle")]
public sealed class Accounts(IntegrationHost host)
{
    internal const string Password = "Sample!Test67";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    internal static HttpClient Client(WebApplicationFactory<Controllers.DesignsController> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    internal static async Task<string> Read(HttpClient client, string path, string key) =>
        (await client.GetFromJsonAsync<JsonElement>(path, Token)).GetProperty(key).GetString()!;

    private static async Task Csrf(HttpClient client)
    {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await Read(client, "/v1/auth/csrf", "token"));
    }

    private static async Task Post(HttpClient client, string action, object body, HttpStatusCode expected)
    {
        using var response = await client.PostAsJsonAsync("/v1/auth/" + action, body, Token);
        Assert.Equal(expected, response.StatusCode);
    }

    internal static async Task Login(HttpClient client, string email)
    {
        await Csrf(client);
        await Post(client, "login", new { email, Password }, HttpStatusCode.NoContent);
    }

    internal async Task<string> Register(HttpClient client)
    {
        var email = $"{Guid.NewGuid()}@example.org";
        await Csrf(client);
        await Post(client, "register", new { email, Password, role = "Admin" }, HttpStatusCode.Accepted);
        await Post(client, "login", new { email, Password }, HttpStatusCode.Unauthorized);
        var verification = new { email, code = host.Inbox.Code(email) };
        await Post(client, "verify-email", verification, HttpStatusCode.NoContent);
        await Post(client, "verify-email", verification, HttpStatusCode.BadRequest);
        await Login(client, email);
        await Csrf(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/v1/admin/users", Token)).StatusCode);
        return email;
    }

    [Fact]
    public async Task NamedRolesAndOverridesAreScopedVersionedAndAudited()
    {
        using var owner = Client(host);
        using var member = Client(host);
        await Register(owner);
        var email = await Register(member);
        var root = "/v1/workspaces/" + await Read(owner, "/v1/workspaces/current", "id");
        var panel = root + "/permissions";
        var role = new { name = "Copy editor", rights = new[] { "Edit" } };
        async Task<HttpStatusCode> Put(HttpClient client, string path, object body) =>
            (await client.PutAsJsonAsync(panel + path, body, Token)).StatusCode;
        Assert.Equal(HttpStatusCode.Conflict, await Put(member, "/roles", role));
        Assert.Equal(HttpStatusCode.Conflict, await Put(owner, "/roles", new { name = "Admin", rights = new[] { "Edit" } }));
        Assert.Equal(HttpStatusCode.Conflict, await Put(owner, "/roles", new { name = "Writer", rights = new[] { "Manage" } }));
        Assert.Equal(HttpStatusCode.NoContent, await Put(owner, "/roles", role));
        Assert.Equal(HttpStatusCode.Conflict, await Put(owner, "/roles", role));
        (await owner.PostAsJsonAsync(root + "/members", new { email, role = role.name }, Token)).EnsureSuccessStatusCode();
        (await member.PostAsJsonAsync(root + "/resumes/sample", new { }, Token)).EnsureSuccessStatusCode();
        var drafts = (await member.GetFromJsonAsync<JsonElement>(root + "/resumes", Token)).GetProperty("drafts");
        var draft = drafts[0].GetProperty("id").GetGuid();
        var assignment = new { email, draft, role = "Reviewer" };
        Assert.Equal(HttpStatusCode.NoContent, await Put(owner, "/assignments", assignment));
        Assert.Equal(HttpStatusCode.Conflict, await Put(owner, "/assignments", assignment));
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(panel, Token)).StatusCode);
        var data = await owner.GetFromJsonAsync<JsonElement>(panel, Token);
        Assert.Equal(3, data.GetProperty("history").GetArrayLength());
        var version = data.GetProperty("roles")[0].GetProperty("version").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, await Put(owner, "/roles", new { role.name, version }));
        var update = new { role.name, version, rights = new[] { "Approve" } };
        Assert.Equal(HttpStatusCode.NoContent, await Put(owner, "/roles", update));
        Assert.Equal(HttpStatusCode.Conflict, await Put(owner, "/roles", update));
        Assert.False((await member.PostAsJsonAsync(root + "/resumes/sample", new { }, Token)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task SiteDelegationCannotGrantIdentityAdminOrReadUnassignedData()
    {
        using var admin = Client(host);
        using var member = Client(host);
        var adminEmail = await Register(admin);
        var email = await Register(member);
        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.True((await users.AddToRoleAsync((await users.FindByEmailAsync(adminEmail))!, "Admin")).Succeeded);
        const string root = "/v1/admin/permissions";
        (await admin.PutAsJsonAsync(root + "/roles", new { name = "Auditor", rights = new[] { "Audit" } }, Token)).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync(root + "/assignments", new { email, role = "Auditor" }, Token)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync(root, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/v1/admin/users", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await member.PutAsJsonAsync(root + "/roles",
            new { name = "Escalation", rights = new[] { "Directory" } }, Token)).StatusCode);
        (await admin.PutAsJsonAsync(root + "/assignments", new { email, expectedRole = "Auditor" }, Token)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(root, Token)).StatusCode);
        (await admin.PutAsJsonAsync(root + "/roles", new { name = "Support", rights = new[] { "Directory", "ManageUsers" } }, Token)).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync(root + "/assignments", new { email, role = "Support" }, Token)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("/v1/admin/users", Token)).StatusCode);
        using var other = Client(host);
        await Register(other);
        var path = "/v1/admin/users/" + await Read(other, "/v1/auth/session", "userId") + "/roles/";
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsync(path + "Admin", null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await member.DeleteAsync(path + "User", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await member.PutAsync(path + "User", null, Token)).StatusCode);
        var userPath = "/v1/admin/users/" + await Read(member, "/v1/auth/session", "userId") + "/roles/User";
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(userPath, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync(userPath, null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/v1/admin/users", Token)).StatusCode);
    }

    [Fact]
    public async Task SharedWorkspacesKeepPersonalDraftsSeparateAndEnforceMembershipChanges()
    {
        using var admin = Client(host);
        using var member = Client(host);
        await Register(admin);
        var email = await Register(member);
        var original = await Read(member, "/v1/workspaces/current", "id");
        var created = await admin.PostAsJsonAsync("/v1/workspaces", new { name = "Engineering" }, Token);
        created.EnsureSuccessStatusCode();
        var createdSpace = await created.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Contains(createdSpace.GetProperty("access").GetProperty("rights").EnumerateArray(), right => right.GetString() == "Manage");
        var id = createdSpace.GetProperty("id").GetGuid();
        var root = $"/v1/workspaces/{id}";
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(root, Token)).StatusCode);
        async Task Change(string? role, string? expectedRole) =>
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync(root + "/members",
                new { email, role, expectedRole }, Token)).StatusCode);
        await Change("Editor", null);
        Assert.Equal(2, (await member.GetFromJsonAsync<JsonElement>(root, Token)).GetProperty("spaces").GetArrayLength());
        Assert.Equal(original, await Read(member, "/v1/workspaces/current", "id"));
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(root + "/members", Token)).StatusCode);
        var samples = await member.PostAsJsonAsync(root + "/resumes/sample", new { }, Token);
        samples.EnsureSuccessStatusCode();
        Assert.Equal(2, (await admin.GetFromJsonAsync<JsonElement>(root + "/resumes", Token)).GetProperty("drafts").GetArrayLength());
        async Task<HttpStatusCode> Delete(HttpClient client, string expectedName)
        {
            using var message = new HttpRequestMessage(HttpMethod.Delete, root) { Content = JsonContent.Create(new { expectedName }) };
            return (await client.SendAsync(message, Token)).StatusCode;
        }
        var rename = new { name = "Product", expectedName = "Engineering" };
        Assert.Equal(HttpStatusCode.Conflict, (await member.PutAsJsonAsync(root, rename, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(root, rename, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(root, rename, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, await Delete(admin, "Engineering"));
        await Change("Viewer", "Editor");
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync(root + "/resumes", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.PostAsJsonAsync(root + "/resumes/sample", new { }, Token)).StatusCode);
        await Change(null, "Viewer");
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(root + "/resumes", Token)).StatusCode);
        Assert.Equal(original, await Read(member, "/v1/workspaces/current", "id"));
        await Change("Admin", null);
        Assert.Equal(HttpStatusCode.Conflict, await Delete(member, "Product"));
        Assert.Equal(HttpStatusCode.NoContent, await Delete(admin, "Product"));
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync(root + "/resumes", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(root, Token)).StatusCode);
        Assert.Single((await admin.GetFromJsonAsync<JsonElement>("/v1/workspaces", Token)).EnumerateArray());
    }

    [Fact]
    public async Task SharedEditorUsesOrdinaryIdentityAndHasNoAdminAccess()
    {
        using var client = Client(host);
        await Csrf(client);
        await Post(client, "login", new { email = "editor@tailorfolio.invalid", password = "TailorFolio!User26" },
            HttpStatusCode.Unauthorized);
        await Post(client, "login", new { email = "demo@user.com", password = "Demo@12356" },
            HttpStatusCode.Unauthorized);
        await Post(client, "login", new { email = "demo@user.com", password = "Demo@123456" },
            HttpStatusCode.NoContent);
        Assert.Equal(AccountContext.SharedEditorId, await Read(client, "/v1/auth/session", "userId"));
        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/v1/access/editor", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/v1/workspaces/current", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/v1/admin/users", Token)).StatusCode);
    }

    [Fact]
    public async Task SharedEditorCannotReceiveOrUseRecoveryCodes()
    {
        using var client = Client(host);
        await Csrf(client);
        const string email = "demo@user.com";
        await Post(client, "forgot-password", new { email }, HttpStatusCode.Accepted);
        Assert.False(host.Inbox.HasMessage(email));

        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var account = await users.FindByIdAsync(AccountContext.SharedEditorId);
        Assert.NotNull(account);
        var code = await users.GeneratePasswordResetTokenAsync(account);
        await Post(client, "reset-password", new { email, code, Password }, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SessionRechecksLockoutAndDoesNotRequireAnAssignedRole()
    {
        using var client = Client(host);
        await Register(client);
        var id = await Read(client, "/v1/auth/session", "userId");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountContext>();
        await db.UserRoles.Where(r => r.UserId == id).ExecuteDeleteAsync(Token);
        var session = await client.GetFromJsonAsync<JsonElement>("/v1/auth/session", Token);
        Assert.Empty(session.GetProperty("roles").EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/v1/access/editor", Token)).StatusCode);

        var until = DateTimeOffset.UtcNow.AddMinutes(5);
        await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(update => update
            .SetProperty(u => u.LockoutEnabled, true).SetProperty(u => u.LockoutEnd, until), Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/v1/auth/session", Token)).StatusCode);
    }

    [Fact]
    public async Task ResetRevokesSessionAndCannotBeReplayed()
    {
        using var client = Client(host);
        var email = await Register(client);
        using var guest = Client(host);
        await Csrf(guest);
        await Post(guest, "forgot-password", new { email = "missing@example.org" }, HttpStatusCode.Accepted);
        await Post(guest, "forgot-password", new { email }, HttpStatusCode.Accepted);
        var reset = new { email, code = host.Inbox.Code(email), password = Password + "2" };
        await Post(guest, "reset-password", reset, HttpStatusCode.NoContent);
        await Post(guest, "reset-password", reset, HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/v1/auth/session", Token)).StatusCode);
        await Post(guest, "login", new { email, Password }, HttpStatusCode.Unauthorized);
        await Post(guest, "login", new { email, reset.password }, HttpStatusCode.NoContent);
        await Csrf(guest);
        await Post(guest, "logout", new { }, HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/v1/auth/session", Token)).StatusCode);
    }

    [Fact]
    public async Task ReusedConnectionIsolatesOwnersEvenForAdmin()
    {
        using var first = Client(host);
        using var second = Client(host);
        var email = await Register(first);
        await Register(second);
        var firstId = await Read(first, "/v1/auth/session", "userId");
        var secondId = await Read(second, "/v1/auth/session", "userId");
        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.True((await users.AddToRoleAsync((await users.FindByEmailAsync(email))!, "Admin")).Succeeded);
        var db = scope.ServiceProvider.GetRequiredService<AccountContext>();
        var a = await Read(first, "/v1/workspaces/current", "id");
        var b = await Read(second, "/v1/workspaces/current", "id");
        Assert.NotEqual(a, b);
        int? process = null;
        foreach (var (owner, expected) in new[] { (firstId, a), (secondId, b), (firstId, a) })
        {
            await using var tx = await db.Database.BeginTransactionAsync(Token);
            var current = ((NpgsqlConnection)db.Database.GetDbConnection()).ProcessID;
            process ??= current;
            Assert.Equal(process, current);
            Assert.Empty(await db.Workspaces.AsNoTracking().ToListAsync(Token));
            await db.SetOwnerAsync(owner, Token);
            Assert.Equal(expected, (await db.Workspaces.AsNoTracking().SingleAsync(Token)).Id.ToString());
            await tx.CommitAsync(Token);
        }
        Assert.Empty(await db.Workspaces.ToListAsync(Token));
        Assert.Equal(HttpStatusCode.NotFound, (await first.GetAsync("/v1/workspaces/" + b, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync("/v1/workspaces/" + a, Token)).StatusCode);
    }

    [Fact]
    public async Task RoleChangesRequireLiveAuthorityAndPreserveAnAdmin()
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountContext>();
        // Let the competing requests reach PostgreSQL independently of the B02 pool.
        var connection = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString()) { Pooling = false };
        await using var concurrent = host.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Accounts", connection.ConnectionString));
        using var raceScope = concurrent.Services.CreateScope();
        var raceDb = raceScope.ServiceProvider.GetRequiredService<AccountContext>();
        Assert.False(new NpgsqlConnectionStringBuilder(raceDb.Database.GetConnectionString()).Pooling);
        using var first = Client(concurrent);
        using var second = Client(concurrent);
        var email = await Register(first);
        await Register(second);
        var firstId = await Read(first, "/v1/auth/session", "userId");
        var secondId = await Read(second, "/v1/auth/session", "userId");
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.True((await users.AddToRoleAsync((await users.FindByEmailAsync(email))!, "Admin")).Succeeded);
        // Other cases seed admins. Restrict the race to these two accounts.
        await db.UserRoles.Where(r => r.RoleId == "Admin" && r.UserId != firstId).ExecuteDeleteAsync(Token);
        var grants = db.UserRoles.Where(r => r.RoleId == "Admin").Select(r => r.UserId);
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/v1/admin/users", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await first.PutAsync($"/v1/admin/users/{firstId}/roles/Admin", null, Token)).StatusCode);
        Assert.Equal(firstId, await grants.SingleAsync(Token));
        var sharedAdmin = $"/v1/admin/users/{AccountContext.SharedEditorId}/roles/Admin";
        Assert.Equal(HttpStatusCode.Forbidden, (await first.PutAsync(sharedAdmin, null, Token)).StatusCode);
        var path = $"/v1/admin/users/{secondId}/roles/Admin";
        first.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await first.PutAsync(path, null, Token)).StatusCode);
        Assert.Equal(firstId, await grants.SingleAsync(Token));
        first.DefaultRequestHeaders.Add("X-CSRF-TOKEN", second.DefaultRequestHeaders.GetValues("X-CSRF-TOKEN"));
        Assert.Equal(HttpStatusCode.BadRequest, (await first.PutAsync(path, null, Token)).StatusCode);
        Assert.Equal(firstId, await grants.SingleAsync(Token));
        await Csrf(first);
        Assert.Equal(HttpStatusCode.NoContent, (await first.PutAsync(path, null, Token)).StatusCode);
        Assert.Equal(2, await grants.CountAsync(Token));
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync("/v1/admin/users", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await first.DeleteAsync(path, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await second.GetAsync("/v1/admin/users", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await second.PutAsync(path, null, Token)).StatusCode);
        Assert.Equal(firstId, await grants.SingleAsync(Token));
        Assert.Equal(HttpStatusCode.Forbidden,
            (await second.DeleteAsync($"/v1/admin/users/{firstId}/roles/Admin", Token)).StatusCode);
        Assert.Equal(firstId, await grants.SingleAsync(Token));
        Assert.Equal(HttpStatusCode.NoContent, (await first.PutAsync(path, null, Token)).StatusCode);
        var results = await Task.WhenAll(first.DeleteAsync($"/v1/admin/users/{firstId}/roles/Admin", Token),
            second.DeleteAsync(path, Token));
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], results.Select(r => r.StatusCode).Order());
        Assert.Equal(results[0].StatusCode == HttpStatusCode.Conflict ? firstId : secondId,
            await grants.SingleAsync(Token));
        await db.Sessions.Where(s => s.UserId == firstId)
            .ExecuteUpdateAsync(update => update.SetProperty(s => s.Expires, DateTimeOffset.UnixEpoch), Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.GetAsync("/v1/auth/session", Token)).StatusCode);
    }
}
