using System.Net.Http.Headers;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ModelContextProtocol.Authentication;
using ModelContextProtocol.Client;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Mcp.IntegrationTests;

internal sealed class McpFixture(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    internal Owner Owner { get; } = new(Guid.NewGuid().ToString(), Guid.NewGuid(), "web");

    internal async Task RegisterAsync(Owner current)
    {
        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = new IdentityUser(current.Actor) { Id = current.Actor, Email = current.Actor + "@example.invalid", EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, "User")).Succeeded);
        var db = scope.ServiceProvider.GetRequiredService<AccountContext>();
        await using (var tx = await db.Database.BeginTransactionAsync(Token))
        {
            await db.SetOwnerAsync(current.Actor, Token);
            db.Workspaces.Add(new(current.Workspace, current.Actor, 1));
            await db.SaveChangesAsync(Token);
            await tx.CommitAsync(Token);
        }
    }

    internal async Task<Grant> GrantAsync(Owner current, Permission[] permissions)
    {
        using var scope = host.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IGrants>();
        return Assert.IsType<Grant>(await store.ApproveAsync(current,
            new(Guid.NewGuid(), "reader", DateTimeOffset.UtcNow.AddMinutes(5), permissions), Token));
    }

    internal HttpClient CreateClient(string? scope, DateTimeOffset? expiresUtc = null, Grant? grant = null,
        string clientId = "reader", string audience = IntegrationHost.Resource, int version = 1,
        WebApplicationFactory<Api.Controllers.DesignsController>? app = null, Owner? caller = null)
    {
        var client = (app ?? host).CreateClient();
        if (scope is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                IssueToken(scope, grant, expiresUtc, clientId, audience, version, caller));
        return client;
    }

    internal string IssueToken(string scope, Grant? grant, DateTimeOffset? expiresUtc = null,
        string clientId = "reader", string audience = IntegrationHost.Resource, int version = 1, Owner? caller = null)
    {
        var expires = expiresUtc?.UtcDateTime ?? DateTime.UtcNow.AddMinutes(5);
        var access = new SecurityTokenDescriptor
        {
            Issuer = IntegrationHost.Issuer,
            Audience = audience,
            TokenType = "at+jwt",
            Expires = expires,
            NotBefore = expires.AddMinutes(-6),
            IssuedAt = expires.AddMinutes(-6),
            SigningCredentials = new(host.SigningKey, SecurityAlgorithms.RsaSha256),
            Claims = new Dictionary<string, object>
            {
                ["scope"] = scope,
                ["sub"] = (caller ?? Owner).Actor,
                ["client_id"] = clientId,
                ["workspace_id"] = (caller ?? Owner).Workspace.ToString(),
                ["grant_id"] = (grant?.Id ?? Guid.NewGuid()).ToString(),
                ["grant_version"] = version
            }
        };
        return new JsonWebTokenHandler().CreateToken(access);
    }

    internal static Task<McpClient> ConnectAsync(HttpClient http, string? protocol = null,
        ClientOAuthOptions? oauth = null, string path = "/mcp") =>
        McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(http.BaseAddress!, path),
            TransportMode = HttpTransportMode.StreamableHttp,
            OAuth = oauth
        }, http), new McpClientOptions { ProtocolVersion = protocol }, cancellationToken: Token);
}
