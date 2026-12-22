using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class Isolation(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string[] OwnerNotes()
    {
        using var fixture = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "evidence-v1.json")));
        var notes = fixture.RootElement.GetProperty("workspaces").EnumerateArray()
            .Select(space => space.GetProperty("markers").GetProperty("ownerNote").GetString()!).ToArray();
        Assert.Equal(2, notes.Length);
        Assert.Equal(2, notes.Distinct().Count());
        Assert.All(notes, note => Assert.False(string.IsNullOrWhiteSpace(note)));
        return notes;
    }

    [Fact]
    public void ScannerDetectsPrivateValuesWithoutRecordingThem()
    {
        var marker = OwnerNotes()[0];
        using var log = new PrivacyLog([marker]);
        log.LogInformation("Synthetic field {Field}", marker);
        Assert.True(log.Exposed);
    }

    [Fact]
    public async Task OnlyOwnersCanReadPrivateFieldsAndByteRanges()
    {
        const int rangeLength = 5;
        var notes = OwnerNotes();
        using var log = new PrivacyLog(notes);
        await using var app = host.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(log));
            builder.ConfigureServices(services => services.AddControllers()
                .AddApplicationPart(typeof(PrivateSamplesController).Assembly));
        });
        using var first = Accounts.Client(app);
        using var second = Accounts.Client(app);
        using var guest = Accounts.Client(app);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var accounts = new Accounts(host);

        async Task<(string Id, string Workspace)> Plant(HttpClient client, string note)
        {
            var email = await accounts.Register(client);
            var user = await users.FindByEmailAsync(email);
            Assert.NotNull(user);
            // Use an existing private Identity column until profile and object storage land.
            user.PhoneNumber = note;
            Assert.True((await users.UpdateAsync(user)).Succeeded);
            return (user.Id, await Accounts.Read(client, "/v1/workspaces/current", "id"));
        }

        var a = await Plant(first, notes[0]);
        var b = await Plant(second, notes[1]);
        Assert.NotEqual(a.Workspace, b.Workspace);
        Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(a.Id))!, "Admin")).Succeeded);

        async Task<string> Inspect(HttpResponseMessage response, HttpStatusCode expected, string? permitted = null)
        {
            var payload = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync(Token));
            var headers = response.Headers.ToString() + response.Content.Headers;
            foreach (var note in notes)
            {
                Assert.False(headers.Contains(note, StringComparison.OrdinalIgnoreCase));
                if (note != permitted) Assert.False(payload.Contains(note, StringComparison.OrdinalIgnoreCase));
                if (!response.IsSuccessStatusCode)
                    Assert.False(payload.Contains(note[..rangeLength], StringComparison.OrdinalIgnoreCase));
            }
            Assert.Equal(expected, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            return payload;
        }

        async Task<string> Read(HttpClient client, string path, HttpStatusCode expected, bool range = false,
            string? permitted = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (range) request.Headers.Range = new RangeHeaderValue(0, rangeLength - 1);
            var before = log.Denials((int)expected);
            using var response = await client.SendAsync(request, Token);
            var payload = await Inspect(response, expected, permitted);
            if (!response.IsSuccessStatusCode)
            {
                Assert.Null(response.Content.Headers.ContentRange);
                Assert.True(log.Denials((int)expected) > before, "Missing redacted denial event.");
            }
            return payload;
        }

        const string admin = "/v1/admin/users";
        await Read(guest, admin, HttpStatusCode.Unauthorized);
        await Read(second, admin, HttpStatusCode.Forbidden);
        var list = await Read(first, admin, HttpStatusCode.OK);
        Assert.True(list.Contains(b.Id, StringComparison.Ordinal));
        Assert.False(list.Contains("phoneNumber", StringComparison.OrdinalIgnoreCase));
        foreach (var (owner, other, workspace, note) in new[]
            { (first, second, a.Workspace, notes[0]), (second, first, b.Workspace, notes[1]) })
        {
            var root = "/v1/test-samples/" + workspace;
            var json = await Read(owner, root + "/note", HttpStatusCode.OK, permitted: note);
            Assert.True(JsonSerializer.Deserialize<JsonElement>(json).GetProperty("note").GetString() == note);
            Assert.True(await Read(owner, root + "/asset", HttpStatusCode.OK, permitted: note) == note);
            Assert.True(await Read(owner, root + "/asset", HttpStatusCode.PartialContent, true) == note[..rangeLength]);
            await Read(guest, root + "/asset", HttpStatusCode.Unauthorized, true);
            await Read(other, root + "/note", HttpStatusCode.NotFound);
            await Read(other, root + "/asset", HttpStatusCode.NotFound);
            await Read(other, root + "/asset", HttpStatusCode.NotFound, true);
            await Read(other, $"/v1/workspaces/{workspace}", HttpStatusCode.NotFound);
            await Read(other, $"/v1/workspaces/{workspace}/print-defaults", HttpStatusCode.NotFound);
        }
        // Send private input through a real validation failure. Neither error nor logs should echo it.
        using var invalid = await second.PostAsJsonAsync($"/v1/workspaces/{b.Workspace}/print-defaults",
            new Batch(Guid.NewGuid(), 0, [new("paper", notes[1])]), Token);
        await Inspect(invalid, HttpStatusCode.UnprocessableEntity);
        await db.UserRoles.Where(r => r.UserId == a.Id && r.RoleId == "User").ExecuteDeleteAsync(Token);
        await Read(first, admin, HttpStatusCode.OK);
        using var selfGrant = await first.PutAsync($"{admin}/{a.Id}/roles/User", null, Token);
        await Inspect(selfGrant, HttpStatusCode.Forbidden);
        Assert.False(await db.UserRoles.AnyAsync(r => r.UserId == a.Id && r.RoleId == "User", Token));
        await Read(first, $"/v1/test-samples/{a.Workspace}/asset", HttpStatusCode.Forbidden, true);
        await Read(first, $"/v1/workspaces/{a.Workspace}", HttpStatusCode.Forbidden);
        await db.UserRoles.Where(r => r.UserId == a.Id && r.RoleId == "Admin").ExecuteDeleteAsync(Token);
        await Read(first, admin, HttpStatusCode.Forbidden);
        await db.Sessions.Where(s => s.UserId == b.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(s => s.Expires, DateTimeOffset.UnixEpoch), Token);
        await Read(second, $"/v1/test-samples/{b.Workspace}/asset", HttpStatusCode.Unauthorized, true);
        Assert.False(log.Exposed, "Private fixture content reached operational logs.");
    }
}
