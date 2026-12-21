using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TailorFolio.Contracts.Catalog;
using TailorFolio.Persistence.Catalog;

namespace TailorFolio.Api.IntegrationTests;

public sealed class CatalogTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> host;

    public CatalogTests(WebApplicationFactory<Program> host) => this.host = host;

    private HttpClient CreateClient(string? scope)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (scope is null)
        {
            return client;
        }

        var scheme = IdentityConstants.ApplicationScheme;
        var options = host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme);
        var identity = new ClaimsIdentity([new Claim("scope", scope)], scheme);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), scheme);
        client.DefaultRequestHeaders.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
        return client;
    }

    [Fact]
    public async Task OwnerCookieCannotAuthorizeMcp()
    {
        using var client = CreateClient("catalog.read");
        using var response = await client.PostAsync("/mcp", null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PublicLivenessSharesTheApiHostWithoutCredentials()
    {
        using var client = CreateClient(null);
        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("other.read", HttpStatusCode.Forbidden)]
    public async Task RequiresReadPermission(string? scope, HttpStatusCode expected)
    {
        using var client = CreateClient(scope);
        using var response = await client.GetAsync("/v1/designs?kind=component", TestContext.Current.CancellationToken);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task ReadsMigratedCatalog()
    {
        var token = TestContext.Current.CancellationToken;
        using var client = CreateClient("catalog.read");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogContext>();
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync(token));
        var before = await db.BuiltIns.AsNoTracking().ToArrayAsync(token);
        var result = await client.GetFromJsonAsync<ComponentList>("/v1/designs?kind=component", token);
        Assert.NotNull(result);
        Assert.Equal(new ComponentVersion("heading", 1), Assert.Single(result.Items));
        Assert.Equal(before, await db.BuiltIns.AsNoTracking().ToArrayAsync(token));
    }

    [Theory]
    [InlineData("/v1/designs")]
    [InlineData("/v1/designs?kind=")]
    [InlineData("/v1/designs?kind=unknown")]
    public async Task RejectsMalformedQueriesWithoutChangingData(string path)
    {
        var token = TestContext.Current.CancellationToken;
        using var client = CreateClient("catalog.read");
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
