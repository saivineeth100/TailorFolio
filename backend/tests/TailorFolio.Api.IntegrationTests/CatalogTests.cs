using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TailorFolio.Contracts.Catalog;
using TailorFolio.Domain.Catalog;
using TailorFolio.Persistence.Catalog;

namespace TailorFolio.Api.IntegrationTests;

public sealed class CatalogTests
{
    private readonly IntegrationHost host;

    public CatalogTests(IntegrationHost host) => this.host = host;

    private async Task<HttpClient> CreateClient(string? scope, string? role = null)
    {
        var client = Accounts.Client(host);
        if (scope is null) return client;

        using var services = host.Services.CreateScope();
        var users = services.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var email = $"{Guid.NewGuid()}@example.org";
        var account = new IdentityUser(email) { Email = email, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(account, Accounts.Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(account, role ?? (scope == "catalog.read" ? "User" : "Admin"))).Succeeded);
        await Accounts.Login(client, email);
        return client;
    }

    [Theory]
    [InlineData("editor", null, HttpStatusCode.Unauthorized)]
    [InlineData("admin", null, HttpStatusCode.Unauthorized)]
    [InlineData("editor", "Admin", HttpStatusCode.Forbidden)]
    [InlineData("admin", "User", HttpStatusCode.Forbidden)]
    [InlineData("editor", "User", HttpStatusCode.NoContent)]
    [InlineData("admin", "Admin", HttpStatusCode.NoContent)]
    public async Task PrivatePagesRequireTheirOwnRole(string page, string? role, HttpStatusCode expected)
    {
        using var client = await CreateClient(role is null ? null : "catalog.read", role);
        using var response = await client.GetAsync($"/v1/access/{page}", TestContext.Current.CancellationToken);
        Assert.Equal(expected, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OwnerCookieCannotAuthorizeMcp()
    {
        using var client = await CreateClient("catalog.read");
        using var response = await client.PostAsync("/mcp", null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PublicLivenessSharesTheApiHostWithoutCredentials()
    {
        using var client = await CreateClient(null);
        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("other.read", HttpStatusCode.Forbidden)]
    public async Task RequiresReadPermission(string? scope, HttpStatusCode expected)
    {
        using var client = await CreateClient(scope);
        using var response = await client.GetAsync("/v1/designs?kind=component", TestContext.Current.CancellationToken);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task ReadsMigratedCatalog()
    {
        var token = TestContext.Current.CancellationToken;
        using var client = await CreateClient("catalog.read");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogContext>();
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync(token));
        var before = await db.BuiltIns.AsNoTracking().ToArrayAsync(token);
        var result = await client.GetFromJsonAsync<ComponentList>("/v1/designs?kind=component", token);
        Assert.NotNull(result);
        var primitives = new[] { "bullet-list", "contact-item", "date-range", "heading", "link", "spacer", "text" };
        Assert.Equal(primitives.Concat(RecordComponents.Keys.Select(key => key.Id)).Order(StringComparer.Ordinal),
            result.Items.Select(item => item.Id));
        Assert.All(result.Items, item => Assert.Equal(1, item.Version));
        Assert.Equal(before, await db.BuiltIns.AsNoTracking().ToArrayAsync(token));
    }

    [Fact]
    public async Task EmptyDatabaseDoesNotReturnRegisteredComponents()
    {
        var token = TestContext.Current.CancellationToken;
        using var client = await CreateClient("catalog.read");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogContext>();
        var entries = await db.BuiltIns.ToArrayAsync(token);
        db.BuiltIns.RemoveRange(entries);
        await db.SaveChangesAsync(token);
        try
        {
            var result = await client.GetFromJsonAsync<ComponentList>("/v1/designs?kind=component", token);
            Assert.NotNull(result);
            Assert.Empty(result.Items);
        }
        finally
        {
            db.BuiltIns.AddRange(entries);
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    [Theory]
    [InlineData("/v1/designs")]
    [InlineData("/v1/designs?kind=")]
    [InlineData("/v1/designs?kind=unknown")]
    public async Task RejectsMalformedQueriesWithoutChangingData(string path)
    {
        var token = TestContext.Current.CancellationToken;
        using var client = await CreateClient("catalog.read");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogContext>();
        var before = await db.BuiltIns.AsNoTracking().ToArrayAsync(token);
        using var invalid = await client.GetAsync(path, token);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var errors = await invalid.Content.ReadFromJsonAsync<ValidationProblemDetails>(token);
        Assert.NotNull(errors);
        Assert.Contains("kind", errors.Errors.Keys);
        Assert.Equal(before, await db.BuiltIns.AsNoTracking().ToArrayAsync(token));
    }
}
