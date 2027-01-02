using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Authentication;
using TailorFolio.Application.Grants;

namespace TailorFolio.Mcp.IntegrationTests;

public sealed class OAuthTests(IntegrationHost host)
{
    [Theory]
    [InlineData("/mcp")]
    [InlineData("/mcp/")]
    public async Task SdkDiscoversIssuerUsesPkceAndRefreshesCatalogAccess(string path)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = new McpFixture(host);
        await fixture.RegisterAsync(fixture.Owner);
        var grant = await fixture.GrantAsync(fixture.Owner, [Permission.Catalog]);
        var issuer = new TestIssuer(fixture, grant);
        using var http = host.CreateDefaultClient(new Uri(IntegrationHost.Resource), issuer);
        var options = new ClientOAuthOptions
        {
            ClientId = grant.Consent.Client,
            RedirectUri = new Uri("https://client.invalid/callback"),
            ScopeSelector = scopes => scopes?.Where(scope => scope is "catalog.read" or "offline_access"),
            AuthorizationCallbackHandler = issuer.AuthorizeAsync
        };

        await using var client = await McpFixture.ConnectAsync(http, oauth: options, path: path);
        Assert.Equal("list_components", Assert.Single(await client.ListToolsAsync(cancellationToken: token)).Name);
        var result = await client.CallToolAsync("list_components", cancellationToken: token);
        Assert.False(result.IsError is true);
        Assert.True(issuer.Refreshed);

        using var scope = host.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<IGrants>().RevokeAsync(fixture.Owner, grant.Id, token));
        var denied = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.CallToolAsync("list_components", cancellationToken: token).AsTask());
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    // Intercept only the synthetic issuer. The API serves its own challenge, metadata and MCP responses.
    private sealed class TestIssuer(McpFixture fixture, Grant grant) : DelegatingHandler
    {
        private const string Authorize = IntegrationHost.Issuer + "/authorize";
        private const string Token = IntegrationHost.Issuer + "/token";
        private string? challenge;
        public bool Refreshed { get; private set; }

        internal Task<AuthorizationResult?> AuthorizeAsync(AuthorizationCallbackContext context, CancellationToken token)
        {
            Assert.Null(challenge);
            Assert.Equal(Authorize, context.AuthorizationUri.GetLeftPart(UriPartial.Path));
            var query = QueryHelpers.ParseQuery(context.AuthorizationUri.Query);
            Assert.Equal("code", query["response_type"].ToString());
            Assert.Equal(grant.Consent.Client, query["client_id"].ToString());
            Assert.Equal(context.RedirectUri.AbsoluteUri, query["redirect_uri"].ToString());
            Assert.Equal(IntegrationHost.Resource, query["resource"].ToString());
            Assert.Equal(new[] { "catalog.read", "offline_access" }, query["scope"].ToString().Split(' ').Order(StringComparer.Ordinal));
            Assert.Equal("S256", query["code_challenge_method"].ToString());
            challenge = query["code_challenge"].ToString();
            return Task.FromResult<AuthorizationResult?>(new AuthorizationResult
            {
                Code = "test-code",
                State = query["state"].ToString(),
                Iss = IntegrationHost.Issuer
            });
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri!.GetLeftPart(UriPartial.Authority) == new Uri(IntegrationHost.Resource).GetLeftPart(UriPartial.Authority))
                return await base.SendAsync(request, token);

            Assert.Null(request.Headers.Authorization);
            if (request.RequestUri.AbsoluteUri == IntegrationHost.Issuer + "/.well-known/oauth-authorization-server")
                return Json(new
                {
                    issuer = IntegrationHost.Issuer,
                    authorization_endpoint = Authorize,
                    token_endpoint = Token,
                    response_types_supported = new[] { "code" },
                    grant_types_supported = new[] { "authorization_code", "refresh_token" },
                    code_challenge_methods_supported = new[] { "S256" },
                    scopes_supported = new[] { "catalog.read", "offline_access" },
                    token_endpoint_auth_methods_supported = new[] { "none" }
                });

            Assert.Equal(Token, request.RequestUri.AbsoluteUri);
            Assert.Equal(HttpMethod.Post, request.Method);
            var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(token));
            Assert.Equal(grant.Consent.Client, form["client_id"].ToString());
            Assert.Equal(IntegrationHost.Resource, form["resource"].ToString());
            if (form["grant_type"] == "authorization_code")
            {
                Assert.Equal("test-code", form["code"].ToString());
                var verifier = Encoding.ASCII.GetBytes(form["code_verifier"].ToString());
                Assert.Equal(challenge, WebEncoders.Base64UrlEncode(SHA256.HashData(verifier)));
            }
            else
            {
                Assert.Equal("refresh_token", form["grant_type"].ToString());
                Assert.Equal("test-refresh", form["refresh_token"].ToString());
                Refreshed = true;
            }

            return Json(new
            {
                access_token = fixture.IssueToken("catalog.read", grant),
                token_type = "Bearer",
                refresh_token = "test-refresh",
                // Expire the first token in the SDK cache immediately after the authorized retry.
                expires_in = Refreshed ? 300 : 0
            });
        }

        private static HttpResponseMessage Json(object value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };
    }
}
