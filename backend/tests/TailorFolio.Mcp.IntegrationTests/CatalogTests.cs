using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Json.Schema;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;

namespace TailorFolio.Mcp.IntegrationTests;

public sealed class CatalogTests(IntegrationHost host)
{
    private HttpClient CreateClient(string? scope, DateTimeOffset? expiresUtc = null)
    {
        var client = host.CreateClient();
        if (scope is null)
        {
            return client;
        }

        const string scheme = BearerTokenDefaults.AuthenticationScheme;
        var options = host.Services.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>().Get(scheme);
        var identity = new ClaimsIdentity([new Claim("scope", scope)], scheme);
        var properties = new AuthenticationProperties { ExpiresUtc = expiresUtc ?? DateTimeOffset.UtcNow.AddMinutes(5) };
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), properties, scheme);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            options.BearerTokenProtector.Protect(ticket));
        return client;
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
        using var http = CreateClient("catalog.read");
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
        var item = Assert.Single(result.StructuredContent.Value.GetProperty("items").EnumerateArray());
        Assert.Equal("built-in", item.GetProperty("origin").GetString());
        Assert.Equal("heading", item.GetProperty("id").GetString());
        Assert.Equal(1, item.GetProperty("version").GetInt32());
    }
}
