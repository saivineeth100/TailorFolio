using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Authentication;
using Npgsql;
using TailorFolio.Application.Grants;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Mcp.IntegrationTests;

public sealed class AuthorizationTests(IntegrationHost host) : IDisposable
{
    private const string Origin = "https://resource.invalid/";
    private const string InspectorCallback = "http://127.0.0.1:6274/oauth/callback";
    private const string Callback = "https://chatgpt.com/connector_platform_oauth_redirect";
    private readonly DirectoryInfo keys = Directory.CreateTempSubdirectory();
    private readonly McpFixture fixture = new(host);
    private readonly string password = Guid.NewGuid() + "a1!A";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => keys.Delete(recursive: true);

    private WebApplicationFactory<Api.Controllers.DesignsController> CreateApp() => host.WithWebHostBuilder(builder =>
        builder.UseSetting("Mcp:LocalIssuer", "true").UseSetting("Mcp:Issuer", Origin)
            .UseSetting("Mcp:KeyDirectory", keys.FullName));

    private static HttpClient Browser(WebApplicationFactory<Api.Controllers.DesignsController> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new(Origin), AllowAutoRedirect = false });

    private async Task RegisterOwnerAsync()
    {
        await fixture.RegisterAsync(fixture.Owner);
        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = await users.FindByIdAsync(fixture.Owner.Actor);
        Assert.True((await users.AddPasswordAsync(user!, password)).Succeeded);
    }

    private static Dictionary<string, string> Inputs(string page, Guid? workspace = null) =>
        Regex.Matches(page, """<input[^>]* name="([^"]+)"[^>]* value="([^"]*)"[^>]*>""")
            .Where(m => workspace == null || m.Groups[1].Value != "choice" ||
                m.Groups[2].Value.StartsWith(workspace + "/", StringComparison.Ordinal))
            .ToDictionary(m => m.Groups[1].Value, m => WebUtility.HtmlDecode(m.Groups[2].Value));

    private async Task<string> SignInAsync(HttpClient browser, Uri uri)
    {
        var login = await browser.GetStringAsync(uri, Token);
        var fields = Inputs(login);
        Assert.Contains("returnUrl", fields.Keys);
        fields["email"] = fixture.Owner.Actor + "@example.invalid";
        fields["password"] = password;
        var signedIn = await browser.PostAsync("/oauth/login", new FormUrlEncodedContent(fields), Token);
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        var consent = await browser.GetStringAsync(signedIn.Headers.Location, Token);
        Assert.Contains("Review app access", consent);
        return consent;
    }

    private async Task<Dictionary<string, string>> ConsentAsync(HttpClient browser, Uri uri, Guid? grant = null)
    {
        var form = Inputs(await SignInAsync(browser, uri));
        Assert.Equal(fixture.Owner.Workspace + "/" + grant, form["choice"]);
        return form;
    }

    private static async Task<Uri> DecideAsync(HttpClient browser, Dictionary<string, string> form, string decision)
    {
        form["decision"] = decision;
        var result = await browser.PostAsync("/oauth/authorize", new FormUrlEncodedContent(form), Token);
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        var redirect = result.Headers.Location!;
        Assert.Equal(form["redirect_uri"], redirect.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(redirect.Query);
        Assert.Equal(Origin, query["iss"].ToString());
        Assert.Equal(form["state"], query["state"].ToString());
        return redirect;
    }

    [Theory]
    [InlineData("/mcp", Callback, "catalog.read", "list_components")]
    [InlineData("/mcp/", Callback, "catalog.read", "list_components")]
    [InlineData("/mcp", "https://claude.ai/api/mcp/auth_callback", "drafts.read", "get_resume")]
    public async Task OfficialClientDiscoversRegistersAndConnects(string path, string callback, string scope, string tool)
    {
        await RegisterOwnerAsync();
        await using var app = CreateApp();
        using var browser = Browser(app);
        using var http = Browser(app);
        var metadata = await http.GetFromJsonAsync<JsonElement>("/.well-known/oauth-authorization-server", Token);
        Assert.Equal(Origin, metadata.GetProperty("issuer").GetString());
        Assert.Equal(Origin + "oauth/register", metadata.GetProperty("registration_endpoint").GetString());
        Assert.True(metadata.GetProperty("authorization_response_iss_parameter_supported").GetBoolean());
        Assert.Equal("S256", Assert.Single(metadata.GetProperty("code_challenge_methods_supported").EnumerateArray()).GetString());
        var options = new ClientOAuthOptions
        {
            RedirectUri = new(callback),
            ScopeSelector = scopes => scopes?.Where(value => value == scope || value == "offline_access"),
            AuthorizationCallbackHandler = async (context, _) =>
            {
                Guid? grant = null;
                if (scope == "drafts.read")
                {
                    // The client registration is now known. Only the matching owner grant can be selected.
                    var id = QueryHelpers.ParseQuery(context.AuthorizationUri.Query)["client_id"].ToString();
                    using var services = app.Services.CreateScope();
                    var store = services.ServiceProvider.GetRequiredService<IGrants>();
                    var consent = new Consent(Guid.NewGuid(), id, DateTimeOffset.UtcNow.AddMinutes(5),
                        [new Permission(tool, Guid.NewGuid()), Permission.Catalog]);
                    grant = Assert.IsType<Grant>(await store.ApproveAsync(fixture.Owner, consent, Token)).Id;
                    Assert.NotNull(await store.ApproveAsync(fixture.Owner,
                        consent with { Client = "different-client", RequestId = Guid.NewGuid() }, Token));
                }
                var form = await ConsentAsync(browser, context.AuthorizationUri, grant);
                var redirect = await DecideAsync(browser, form, "allow");
                var query = QueryHelpers.ParseQuery(redirect.Query);
                return new AuthorizationResult
                {
                    Code = query["code"].ToString(),
                    State = query["state"].ToString(),
                    Iss = query["iss"].ToString()
                };
            }
        };
        await using var client = await McpFixture.ConnectAsync(http, oauth: options, path: path);
        Assert.Equal(tool, Assert.Single(await client.ListToolsAsync(cancellationToken: Token)).Name);
        if (scope == "catalog.read")
            Assert.False((await client.CallToolAsync(tool, cancellationToken: Token)).IsError is true);
    }

    [Fact]
    public async Task SharedWorkspaceReconnectOffersOneCatalogChoiceAndKeepsTheOriginalExpiry()
    {
        await RegisterOwnerAsync();
        var studio = new McpFixture(host);
        await studio.RegisterAsync(studio.Owner);
        var member = fixture.Owner with { Workspace = studio.Owner.Workspace };
        await using var app = CreateApp();
        using var services = app.Services.CreateScope();
        var directory = services.ServiceProvider.GetRequiredService<WorkspaceDirectory>();
        Assert.True(await directory.RenameAsync(studio.Owner, "TailorFolio Studio", "Personal workspace", Token));
        Assert.True(await directory.ChangeAsync(studio.Owner, member.Actor + "@example.invalid", "Editor", null, Token));
        var store = services.ServiceProvider.GetRequiredService<IGrants>();
        using var browser = Browser(app);
        using var http = Browser(app);
        var options = new ClientOAuthOptions
        {
            RedirectUri = new(Callback),
            AuthorizationCallbackHandler = async (context, _) =>
            {
                var uri = context.AuthorizationUri;
                var id = QueryHelpers.ParseQuery(uri.Query)["client_id"].ToString();
                var consent = new Consent(Guid.NewGuid(), id, DateTimeOffset.UtcNow.AddDays(2), [Permission.Catalog]);
                var latest = Assert.IsType<Grant>(await store.ApproveAsync(member, consent, Token));
                var older = consent with { RequestId = Guid.NewGuid(), Expires = consent.Expires.AddDays(-1) };
                Assert.NotNull(await store.ApproveAsync(member, older, Token));

                var page = await SignInAsync(browser, uri);
                Assert.Single(Regex.Matches(page, "TailorFolio Studio"));
                Assert.Contains("Reuse existing access", page);
                Assert.Equal(2, Regex.Matches(page, "name=\"choice\"").Count);
                var form = Inputs(page, member.Workspace);
                Assert.Equal(member.Workspace + "/" + latest.Id, form["choice"]);
                var redirect = await DecideAsync(browser, form, "allow");
                var saved = await store.ForClientAsync(member, id, Token);
                Assert.Equal(2, saved.Count);
                Assert.Equal(latest.Consent.Expires, saved[0].Consent.Expires);
                var query = QueryHelpers.ParseQuery(redirect.Query);
                return new AuthorizationResult
                {
                    Code = query["code"].ToString(),
                    State = query["state"].ToString(),
                    Iss = query["iss"].ToString()
                };
            }
        };
        await using var client = await McpFixture.ConnectAsync(http, protocol: "2025-11-25", oauth: options);
        Assert.Equal("list_components", Assert.Single(await client.ListToolsAsync(cancellationToken: Token)).Name);
        Assert.False((await client.CallToolAsync("list_components", cancellationToken: Token)).IsError is true);
    }

    [Fact]
    public async Task ConcurrentCatalogApprovalsAreScopedAndNeverReactivateRevokedAccess()
    {
        await RegisterOwnerAsync();
        using var setup = host.Services.CreateScope();
        var database = setup.ServiceProvider.GetRequiredService<AccountContext>();
        // Bypass the single-connection test pool so both approvals reach PostgreSQL independently.
        var connection = new NpgsqlConnectionStringBuilder(database.Database.GetConnectionString()) { Pooling = false };
        await using var app = host.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Accounts", connection.ConnectionString));
        async Task<Grant> ConnectAsync(string client)
        {
            using var services = app.Services.CreateScope();
            var store = services.ServiceProvider.GetRequiredService<IGrants>();
            return Assert.IsType<Grant>(await store.ConnectCatalogAsync(fixture.Owner, client, Token));
        }

        var pair = await Task.WhenAll(ConnectAsync("one"), ConnectAsync("one"));
        Assert.Equal(pair[0].Id, pair[1].Id);
        Assert.Equal(pair[0].Consent.Expires, pair[1].Consent.Expires);
        Assert.NotEqual(pair[0].Id, (await ConnectAsync("two")).Id);
        using var scope = app.Services.CreateScope();
        var grants = scope.ServiceProvider.GetRequiredService<IGrants>();
        Assert.True(await grants.RevokeAsync(fixture.Owner, pair[0].Id, Token));
        Assert.Empty(await grants.ForClientAsync(fixture.Owner, "one", Token));
        Assert.NotEqual(pair[0].Id, (await ConnectAsync("one")).Id);
    }

    [Fact]
    public async Task InspectorRequiresAnExactPublicNativeCallback()
    {
        await using var app = CreateApp();
        using var client = Browser(app);
        async Task RejectAsync(string uri, string type = "native", string method = "none")
        {
            using var response = await client.PostAsJsonAsync("/oauth/register", new
            {
                redirect_uris = new[] { uri },
                application_type = type,
                token_endpoint_auth_method = method
            }, Token);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal("invalid_redirect_uri", error.GetProperty("error").GetString());
        }

        await RejectAsync(InspectorCallback, type: "web");
        await RejectAsync(InspectorCallback, method: "client_secret_basic");
        await RejectAsync("http://127.0.0.1:6275/oauth/callback");
        await RejectAsync("http://127.0.0.1:6274/other");
        await RejectAsync("http://example.invalid:6274/oauth/callback");
        await RejectAsync(InspectorCallback + "?other");
    }

    [Theory]
    [InlineData(Callback, "web")]
    [InlineData(InspectorCallback, "native")]
    public async Task PublicClientRequiresConsentAndRotatesTokensUntilRevoked(string callback, string applicationType)
    {
        await RegisterOwnerAsync();
        await using var app = CreateApp();
        using var browser = Browser(app);
        using var client = Browser(app);
        const string scopes = "catalog.read drafts.arrange drafts.create drafts.read evidence.search operations.read proposals.create offline_access";
        Task<HttpResponseMessage> Register(string uri) => client.PostAsJsonAsync("/oauth/register",
            new
            {
                redirect_uris = new[] { uri },
                application_type = applicationType,
                scope = scopes,
                response_types = new[] { "code" },
                grant_types = new[] { "authorization_code", "refresh_token" },
                token_endpoint_auth_method = "none"
            }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, (await Register(callback + "?other")).StatusCode);
        var registration = await Register(callback);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var metadata = await registration.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.False(metadata.TryGetProperty("client_secret", out _));
        var id = metadata.GetProperty("client_id").GetString()!;
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var request = new Dictionary<string, string?>
        {
            ["client_id"] = id,
            ["response_type"] = "code",
            ["redirect_uri"] = callback,
            ["resource"] = IntegrationHost.Resource + "/",
            ["scope"] = scopes,
            ["state"] = Guid.NewGuid().ToString(),
            ["code_challenge_method"] = "S256",
            ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
        };
        var uri = new Uri(QueryHelpers.AddQueryString(Origin + "oauth/authorize", request));
        if (callback == InspectorCallback)
        {
            var otherPort = new Dictionary<string, string?>(request) { ["redirect_uri"] = "http://127.0.0.1:6275/oauth/callback" };
            var mismatch = await browser.GetAsync(QueryHelpers.AddQueryString(Origin + "oauth/authorize", otherPort), Token);
            Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
            Assert.Null(mismatch.Headers.Location);
        }
        var noChallenge = request.Where(pair => !pair.Key.StartsWith("code_challenge", StringComparison.Ordinal));
        var denied = await browser.GetAsync(QueryHelpers.AddQueryString(Origin + "oauth/authorize", noChallenge), Token);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        Assert.Null(denied.Headers.Location);
        Assert.Contains("invalid_request", await denied.Content.ReadAsStringAsync(Token));
        var form = await ConsentAsync(browser, uri);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/oauth/authorize",
            new FormUrlEncodedContent(form.Where(p => p.Key != "__RequestVerificationToken")), Token)).StatusCode);
        var denial = await DecideAsync(browser, form, "deny");
        Assert.Equal("access_denied", QueryHelpers.ParseQuery(denial.Query)["error"].ToString());
        var redirect = await DecideAsync(browser, form, "allow");
        var code = QueryHelpers.ParseQuery(redirect.Query)["code"].ToString();
        Assert.NotEmpty(code);
        Task<HttpResponseMessage> Exchange(Dictionary<string, string> values) =>
            client.PostAsync("/oauth/token", new FormUrlEncodedContent(values), Token);
        var exchange = new Dictionary<string, string>
        {
            ["client_id"] = id,
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = callback,
            ["code_verifier"] = verifier,
            ["resource"] = IntegrationHost.Resource + "/"
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await Exchange(new(exchange) { ["resource"] = "https://other.invalid/" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Exchange(new(exchange) { ["code_verifier"] = verifier + "x" })).StatusCode);
        var issued = await Exchange(exchange);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        var tokens = await issued.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.DoesNotContain("drafts.read", tokens.GetProperty("scope").GetString());
        var access = tokens.GetProperty("access_token").GetString()!;
        var refresh = new Dictionary<string, string>
        {
            ["client_id"] = id,
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = tokens.GetProperty("refresh_token").GetString()!
        };
        await using var restarted = CreateApp();
        using var resource = Browser(restarted);
        resource.DefaultRequestHeaders.Authorization = new("Bearer", access);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await resource.GetAsync("/mcp/", Token)).StatusCode);
        await using (var mcp = await McpFixture.ConnectAsync(resource, protocol: "2025-11-25"))
            Assert.Equal("list_components", Assert.Single(await mcp.ListToolsAsync(cancellationToken: Token)).Name);
        var revoked = await client.PostAsync("/oauth/revoke", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["client_id"] = id, ["token"] = access }), Token);
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await resource.GetAsync("/mcp", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Exchange(new(refresh) { ["scope"] = "drafts.read" })).StatusCode);
        var rotated = await Exchange(refresh);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var next = await rotated.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.NotEqual(refresh["refresh_token"], next.GetProperty("refresh_token").GetString());
        refresh["refresh_token"] = next.GetProperty("refresh_token").GetString()!;
        resource.DefaultRequestHeaders.Authorization = new("Bearer", next.GetProperty("access_token").GetString());
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await resource.GetAsync("/mcp", Token)).StatusCode);
        var connections = Inputs(await browser.GetStringAsync("/oauth/connections", Token));
        var disconnected = await browser.PostAsync("/oauth/connections", new FormUrlEncodedContent(connections), Token);
        Assert.Equal(HttpStatusCode.Redirect, disconnected.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await resource.GetAsync("/mcp", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Exchange(refresh)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Exchange(exchange)).StatusCode);
    }
}
