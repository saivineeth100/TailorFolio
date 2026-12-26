using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Json.Schema;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ModelContextProtocol.Client;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Catalog;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Mcp.IntegrationTests;

public sealed class CatalogTests(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly Owner owner = new(Guid.NewGuid().ToString(), Guid.NewGuid(), "web");

    private async Task<Grant> ApproveAsync(Owner? subject = null)
    {
        var current = subject ?? owner;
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
        var store = scope.ServiceProvider.GetRequiredService<IGrants>();
        return Assert.IsType<Grant>(await store.ApproveAsync(current,
            new(Guid.NewGuid(), "reader", DateTimeOffset.UtcNow.AddMinutes(5), [Permission.Catalog]), Token));
    }

    private HttpClient CreateClient(string? scope, DateTimeOffset? expiresUtc = null, Grant? grant = null,
        string clientId = "reader", string audience = IntegrationHost.Resource, int version = 1)
    {
        var client = host.CreateClient();
        if (scope is null) return client;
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
                ["sub"] = owner.Actor,
                ["client_id"] = clientId,
                ["workspace_id"] = owner.Workspace.ToString(),
                ["grant_id"] = (grant?.Id ?? Guid.NewGuid()).ToString(),
                ["grant_version"] = version
            }
        };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JsonWebTokenHandler().CreateToken(access));
        return client;
    }

    [Fact]
    public async Task TokenCannotSelfApproveOrOutliveItsGrant()
    {
        var grant = await ApproveAsync();
        using var http = CreateClient("catalog.read", grant: grant);
        using var self = await http.PostAsync($"/v1/workspaces/{owner.Workspace}/grants", null, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, self.StatusCode);
        using var wrong = CreateClient("catalog.read", grant: grant, audience: "https://other.invalid/mcp");
        using var denied = await wrong.PostAsync("/mcp", null, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        foreach (var client in new[] { CreateClient("other.read", grant: grant),
            CreateClient("catalog.read", grant: grant, clientId: "other"), CreateClient("catalog.read", grant: grant, version: 2) })
        {
            using (client)
            {
                using var mismatch = await client.PostAsync("/mcp", null, Token);
                Assert.Equal(HttpStatusCode.Forbidden, mismatch.StatusCode);
            }
        }
        using var scope = host.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<IGrants>().RevokeAsync(owner, grant.Id, Token));
        using var rejected = await http.PostAsync("/mcp", null, Token);
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
    }

    [Theory]
    [InlineData("/v1/designs?kind=component")]
    [InlineData("/v1/access/editor")]
    [InlineData("/v1/access/admin")]
    public async Task McpTokenCannotAuthorizeOwnerApi(string path)
    {
        using var client = CreateClient("catalog.read");
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("other.read", HttpStatusCode.Forbidden)]
    public async Task RejectsUnauthorizedMcpPosts(string? scope, HttpStatusCode expected)
    {
        using var client = CreateClient(scope);
        using var response = await client.PostAsync("/mcp", null, TestContext.Current.CancellationToken);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task RejectsExpiredBearerAtMcpEndpoint()
    {
        using var client = CreateClient("catalog.read", DateTimeOffset.UnixEpoch);
        using var response = await client.PostAsync("/mcp", null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DiscoversAndCallsCatalogOnPinnedProtocol()
    {
        var token = TestContext.Current.CancellationToken;
        using var http = CreateClient("other.read catalog.read", grant: await ApproveAsync());
        var foreign = new Owner(Guid.NewGuid().ToString(), Guid.NewGuid(), "web");
        await ApproveAsync(foreign);
        using var scope = host.Services.CreateScope();
        var components = scope.ServiceProvider.GetRequiredService<ICustomComponents>();
        var definition = JsonSerializer.Deserialize<JsonElement>("""
            {"schemaVersion":1,"name":"Shared label","recordKind":"project",
             "blocks":[{"id":"text","version":1,"slots":{"text":{"field":"overview"}}}]}
            """);
        var ownId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        Assert.NotNull((await components.SaveAsync(owner, ownId, new(Guid.NewGuid(), 0, definition), token)).Saved);
        Assert.NotNull((await components.SaveAsync(foreign, foreignId, new(Guid.NewGuid(), 0, definition), token)).Saved);
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(http.BaseAddress!, "/mcp"),
            TransportMode = HttpTransportMode.StreamableHttp
        }, http);
        const string protocol = "2026-07-28";
        await using var client = await McpClient.CreateAsync(transport,
            new McpClientOptions { ProtocolVersion = protocol }, cancellationToken: token);
        Assert.Equal(protocol, client.NegotiatedProtocolVersion);
        var tool = Assert.Single(await client.ListToolsAsync(cancellationToken: token));
        Assert.Equal("list_components", tool.Name);
        Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.NotNull(tool.ProtocolTool.OutputSchema);
        var schema = JsonSchema.FromText(tool.ProtocolTool.OutputSchema.Value.GetRawText());

        var result = await client.CallToolAsync(tool.Name, cancellationToken: token);
        Assert.False(result.IsError is true);
        Assert.NotNull(result.StructuredContent);
        Assert.True(schema.Evaluate(result.StructuredContent.Value).IsValid);
        var items = result.StructuredContent.Value.GetProperty("items").EnumerateArray().ToArray();
        var custom = Assert.Single(items, item => item.GetProperty("origin").GetString() == "custom");
        Assert.Equal(ownId.ToString(), custom.GetProperty("id").GetString());
        Assert.Equal("Shared label", custom.GetProperty("definition").GetProperty("name").GetString());
        Assert.DoesNotContain(items, item => item.GetProperty("id").GetString() == foreignId.ToString());
        var builtIns = items.Where(item => item.GetProperty("origin").GetString() == "built-in").ToArray();
        var primitives = new[] { "bullet-list", "contact-item", "date-range", "heading", "link", "spacer", "text" };
        Assert.Equal(primitives.Concat(RecordComponents.Keys.Select(key => key.Id)).Order(StringComparer.Ordinal),
            builtIns.Select(item => item.GetProperty("id").GetString()));
        Assert.All(builtIns, item =>
        {
            Assert.Equal("built-in", item.GetProperty("origin").GetString());
            Assert.Equal(1, item.GetProperty("version").GetInt32());
        });
    }
}
