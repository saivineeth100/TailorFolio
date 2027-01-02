using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Json.Schema;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Profiles;
using TailorFolio.Application.Proposals;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Matching;
using TailorFolio.Domain.Profiles;

namespace TailorFolio.Mcp.IntegrationTests;

public sealed class CatalogTests(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly McpFixture fixture = new(host);
    private Owner Owner => fixture.Owner;

    private async Task<Grant> ApproveAsync(Owner? subject = null)
    {
        var current = subject ?? Owner;
        await fixture.RegisterAsync(current);
        return await fixture.GrantAsync(current, [Permission.Catalog]);
    }

    private const string MetadataPath = "/.well-known/oauth-protected-resource/mcp";

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    public async Task ChallengesWithTheConfiguredProtectedResourceMetadata(string suffix)
    {
        using var http = host.CreateDefaultClient(new Uri(IntegrationHost.Resource));
        using var response = await http.PostAsync(IntegrationHost.Resource + suffix, null, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var challenge = Assert.Single(response.Headers.WwwAuthenticate);
        Assert.Equal("Bearer", challenge.Scheme);
        var metadata = new Uri(new Uri(IntegrationHost.Resource), MetadataPath);
        Assert.Contains($"""resource_metadata="{metadata}" """.TrimEnd(), challenge.Parameter, StringComparison.Ordinal);
        using var probe = await http.GetAsync(IntegrationHost.Resource + suffix, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, probe.StatusCode);
        Assert.Equal(challenge, Assert.Single(probe.Headers.WwwAuthenticate));
        using var document = await http.GetFromJsonAsync<JsonDocument>(MetadataPath + suffix, Token);
        var resource = Assert.IsType<JsonDocument>(document).RootElement;
        using var root = await http.GetFromJsonAsync<JsonDocument>("/.well-known/oauth-protected-resource" + suffix, Token);
        Assert.True(JsonElement.DeepEquals(resource, root!.RootElement));
        Assert.Equal(IntegrationHost.Resource, resource.GetProperty("resource").GetString());
        Assert.Equal(IntegrationHost.Issuer, Assert.Single(resource.GetProperty("authorization_servers").EnumerateArray()).GetString());
        Assert.Equal(new[] { "catalog.read", "drafts.arrange", "drafts.create", "drafts.read", "evidence.search", "operations.read", "proposals.create" },
            resource.GetProperty("scopes_supported").EnumerateArray().Select(scope => scope.GetString()));
    }

    [Theory]
    [InlineData("", "127.0.0.1", true)]
    [InlineData("/", "127.0.0.1", true)]
    [InlineData("/", "192.0.2.1", false)]
    public async Task OnlyTrustsHttpsForwardedByLocalProxy(string suffix, string remote, bool trusted)
    {
        var context = await host.Server.SendAsync(http =>
        {
            http.Connection.RemoteIpAddress = IPAddress.Parse(remote);
            http.Request.Scheme = "http";
            http.Request.Host = new HostString(new Uri(IntegrationHost.Resource).Host);
            http.Request.Headers["X-Forwarded-Proto"] = "https";
            http.Request.Method = HttpMethods.Get;
            http.Request.Path = MetadataPath + suffix;
        }, Token);
        Assert.Equal(trusted, context.Response.StatusCode == StatusCodes.Status200OK);
        if (trusted) Assert.StartsWith("application/json", context.Response.ContentType, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingIssuerKeepsBothRoutesClosedWithoutAdvertisingInvalidMetadata()
    {
        await using var app = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton(new ResourceServer("", IntegrationHost.Resource))));
        using var http = app.CreateDefaultClient(new Uri(IntegrationHost.Resource));
        foreach (var suffix in new[] { "", "/" })
        {
            using var response = await http.PostAsync(IntegrationHost.Resource + suffix, null, Token);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            var challenge = Assert.Single(response.Headers.WwwAuthenticate);
            Assert.Equal("Bearer", challenge.Scheme);
            Assert.Null(challenge.Parameter);
            using var metadata = await http.GetAsync(MetadataPath + suffix, Token);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, metadata.StatusCode);
            Assert.True(metadata.Headers.CacheControl?.NoStore);
        }
    }

    [Fact]
    public async Task TokenCannotSelfApproveOrOutliveItsGrant()
    {
        var grant = await ApproveAsync();
        using var http = fixture.CreateClient("catalog.read", grant: grant);
        using var self = await http.PostAsync($"/v1/workspaces/{Owner.Workspace}/grants", null, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, self.StatusCode);
        using var wrong = fixture.CreateClient("catalog.read", grant: grant, audience: "https://other.invalid/mcp");
        using var denied = await wrong.PostAsync("/mcp", null, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        foreach (var client in new[] { fixture.CreateClient("other.read", grant: grant),
            fixture.CreateClient("catalog.read", grant: grant, clientId: "other"), fixture.CreateClient("catalog.read", grant: grant, version: 2) })
        {
            using (client)
            {
                using var mismatch = await client.PostAsync("/mcp", null, Token);
                Assert.Equal(HttpStatusCode.Forbidden, mismatch.StatusCode);
            }
        }
        using var scope = host.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<IGrants>().RevokeAsync(Owner, grant.Id, Token));
        using var rejected = await http.PostAsync("/mcp", null, Token);
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
    }

    [Theory]
    [InlineData("/v1/designs?kind=component")]
    [InlineData("/v1/access/editor")]
    [InlineData("/v1/access/admin")]
    public async Task McpTokenCannotAuthorizeOwnerApi(string path)
    {
        using var client = fixture.CreateClient("catalog.read");
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("other.read", HttpStatusCode.Forbidden)]
    public async Task RejectsUnauthorizedMcpPosts(string? scope, HttpStatusCode expected)
    {
        using var client = fixture.CreateClient(scope);
        using var response = await client.PostAsync("/mcp", null, TestContext.Current.CancellationToken);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task RejectsExpiredBearerAtMcpEndpoint()
    {
        using var client = fixture.CreateClient("catalog.read", DateTimeOffset.UnixEpoch);
        using var response = await client.PostAsync("/mcp", null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null, "2026-07-28")]
    [InlineData("2026-07-28", "2026-07-28")]
    [InlineData("2025-11-25", "2025-11-25")]
    [InlineData("2025-06-18", "2025-06-18")]
    [InlineData("2025-03-26", "2025-03-26")]
    public async Task NegotiatesCatalogAccessAndRechecksConsent(string? requested, string expected)
    {
        var grant = await ApproveAsync();
        using var http = fixture.CreateClient("catalog.read", grant: grant);
        await using var client = await McpFixture.ConnectAsync(http, requested);
        Assert.Equal(expected, client.NegotiatedProtocolVersion);
        var tool = Assert.Single(await client.ListToolsAsync(cancellationToken: Token));
        Assert.Equal("list_components", tool.Name);
        var result = await client.CallToolAsync(tool.Name, cancellationToken: Token);
        Assert.False(result.IsError is true);
        Assert.NotEmpty(result.Content);

        using var scope = host.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<IGrants>().RevokeAsync(Owner, grant.Id, Token));
        var denied = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.CallToolAsync(tool.Name, cancellationToken: Token).AsTask());
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task DiscoversAndCallsWorkspaceCatalog()
    {
        var token = TestContext.Current.CancellationToken;
        using var http = fixture.CreateClient("other.read catalog.read", grant: await ApproveAsync());
        var foreignFixture = new McpFixture(host);
        var foreign = foreignFixture.Owner;
        var foreignGrant = await ApproveAsync(foreign);
        using var scope = host.Services.CreateScope();
        var components = scope.ServiceProvider.GetRequiredService<ICustomComponents>();
        var definition = JsonSerializer.Deserialize<JsonElement>("""
            {"schemaVersion":1,"name":"Shared label","recordKind":"project",
             "blocks":[{"id":"text","version":1,"slots":{"text":{"field":"overview"}}}]}
            """);
        var ownId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        Assert.NotNull((await components.SaveAsync(Owner, ownId, new(Guid.NewGuid(), 0, definition), token)).Saved);
        Assert.NotNull((await components.SaveAsync(foreign, foreignId, new(Guid.NewGuid(), 0, definition), token)).Saved);
        await using var client = await McpFixture.ConnectAsync(http);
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
        var query = scope.ServiceProvider.GetRequiredService<ListComponents>();
        var editorComponents = await query.ExecuteAsync(Owner.Actor, null, token);
        Assert.Equal(editorComponents.Select(row => (row.Key.Id, row.Key.Version)).OrderBy(key => key.Id, StringComparer.Ordinal),
            items.Select(row => (Id: row.GetProperty("id").GetString()!, Version: row.GetProperty("version").GetInt32()))
                .OrderBy(key => key.Id, StringComparer.Ordinal));
        using var foreignHttp = foreignFixture.CreateClient("catalog.read", grant: foreignGrant);
        await using var foreignClient = await McpFixture.ConnectAsync(foreignHttp);
        var foreignResult = await foreignClient.CallToolAsync(tool.Name, cancellationToken: token);
        var foreignItems = Assert.IsType<JsonElement>(foreignResult.StructuredContent).GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(items.Length, foreignItems.Length);
        Assert.Equal(foreignId.ToString(), Assert.Single(foreignItems, item => item.GetProperty("origin").GetString() == "custom")
            .GetProperty("id").GetString());
        Assert.DoesNotContain(foreignItems, item => item.GetProperty("id").GetString() == ownId.ToString());
        const string catalog = "tailorfolio://catalog/components";
        Assert.Equal(catalog, Assert.Single(await client.ListResourcesAsync(cancellationToken: token)).Uri);
        Assert.Equal(catalog + "/{id}/{version}",
            Assert.Single(await client.ListResourceTemplatesAsync(cancellationToken: token)).UriTemplate);
        var read = await client.ReadResourceAsync(catalog + "/" + ownId + "/1", cancellationToken: token);
        var text = Assert.IsType<TextResourceContents>(Assert.Single(read.Contents)).Text;
        using var resource = JsonDocument.Parse(text);
        Assert.Equal(ownId.ToString(), resource.RootElement.GetProperty("id").GetString());
        foreach (var hidden in new[] { catalog + "/" + foreignId + "/1", catalog + "/" + ownId + "/2" })
            await Assert.ThrowsAsync<McpProtocolException>(() => client.ReadResourceAsync(hidden, cancellationToken: token).AsTask());
        Assert.Empty(await client.ListPromptsAsync(cancellationToken: token));
        await Assert.ThrowsAsync<McpProtocolException>(() => client.GetPromptAsync("review_missing_evidence", cancellationToken: token).AsTask());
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

    [Fact]
    public async Task ToolDiscoveryUsesExactConsentAndProposalRetriesCannotOutliveRevocation()
    {
        await fixture.RegisterAsync(Owner);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var jobs = services.GetRequiredService<IMatchingContext>();
        var profiles = services.GetRequiredService<IProfiles>();
        var drafts = services.GetRequiredService<IDrafts>();
        var job = new Job(Guid.NewGuid(), "Platform", "Engineer", new(2026, 12, 19), null, null, []);
        Assert.Equal(1, (await jobs.SaveJobAsync(Owner, new(Guid.NewGuid(), 0, job), Token)).Version);
        var otherJob = job with { Id = Guid.NewGuid() };
        Assert.Equal(1, (await jobs.SaveJobAsync(Owner, new(Guid.NewGuid(), 0, otherJob), Token)).Version);
        var record = Guid.NewGuid();
        var otherRecord = Guid.NewGuid();
        foreach (var id in new[] { record, otherRecord })
            Assert.NotNull((await profiles.SaveAsync(Owner, new(Guid.NewGuid(), id, 0, RecordKind.Project,
                [new("overview", "I built deployment tooling.", Visibility.Eligible)]), Token)).Saved);
        var draft = Assert.IsType<DraftReference>((await drafts.CreateAsync(Owner, new(Guid.NewGuid(), "Draft", job.Id,
            [new(record, 1, ["overview"]), new(otherRecord, 1, ["overview"])], []), Token)).Saved);
        var snapshot = Assert.IsType<DraftSnapshot>(await drafts.ReadAsync(Owner, draft.Id, Token));
        Guid Item(Guid source) => Guid.Parse(Assert.Single(snapshot.Fields,
            f => f.Source?.Field.Record.Value == source.ToString()).Target.Item.Value);
        var item = Item(record);
        const string search = "search_evidence";
        const string tailor = "tailor_resume";
        var grant = await fixture.GrantAsync(Owner, [new(search, record, "overview", Application: job.Id),
            new(tailor, draft.Id, ProposalTarget.ConsentField(item, "overview"), Application: job.Id)]);
        using var readerHttp = fixture.CreateClient("evidence.search catalog.read", grant: grant);
        await using var reader = await McpFixture.ConnectAsync(readerHttp);
        Assert.Equal(search, Assert.Single(await reader.ListToolsAsync(cancellationToken: Token)).Name);
        Assert.Equal("review_missing_evidence", Assert.Single(await reader.ListPromptsAsync(cancellationToken: Token)).Name);
        Assert.Single((await reader.GetPromptAsync("review_missing_evidence", cancellationToken: Token)).Messages);
        Assert.Empty(await reader.ListResourcesAsync(cancellationToken: Token));
        Assert.Empty(await reader.ListResourceTemplatesAsync(cancellationToken: Token));
        await Assert.ThrowsAsync<McpProtocolException>(() => reader.ReadResourceAsync(
            "tailorfolio://catalog/components/heading/1", cancellationToken: Token).AsTask());

        Dictionary<string, object?> SearchArguments(Guid application) => new()
        {
            ["application"] = application,
            ["request"] = new { descriptionVersion = 1, criteria = new[] { new { topic = "deployment tooling", priority = "Required", setting = "Any" } } }
        };
        var evidence = Assert.IsType<JsonElement>((await reader.CallToolAsync(search, SearchArguments(job.Id),
            cancellationToken: Token)).StructuredContent);
        var assessment = Assert.Single(evidence.GetProperty("assessments").EnumerateArray());
        var match = Assert.Single(assessment.GetProperty("matches").EnumerateArray());
        Assert.Equal(record.ToString(), match.GetProperty("record").GetString());
        Assert.True((await reader.CallToolAsync(search, SearchArguments(otherJob.Id), cancellationToken: Token)).IsError);
        Assert.True((await reader.CallToolAsync("list_components", cancellationToken: Token)).IsError);

        using var writerHttp = fixture.CreateClient("proposals.create", grant: grant);
        await using var writer = await McpFixture.ConnectAsync(writerHttp);
        Assert.Equal(tailor, Assert.Single(await writer.ListToolsAsync(cancellationToken: Token)).Name);
        Assert.Empty(await writer.ListPromptsAsync(cancellationToken: Token));
        await Assert.ThrowsAsync<McpProtocolException>(() => writer.GetPromptAsync("review_missing_evidence", cancellationToken: Token).AsTask());
        var key = Guid.NewGuid();
        Dictionary<string, object?> ProposalArguments(Guid target, string focus = "concision") => new()
        {
            ["draft"] = draft.Id,
            ["request"] = new { requestId = key, item = target, key = "overview", intent = new { focus, style = "concise", maxWords = 8, language = "en" } }
        };
        Assert.True((await reader.CallToolAsync(tailor, ProposalArguments(item), cancellationToken: Token)).IsError);
        Assert.True((await writer.CallToolAsync(tailor, ProposalArguments(Item(otherRecord)), cancellationToken: Token)).IsError);
        var proposed = Assert.IsType<JsonElement>((await writer.CallToolAsync(tailor, ProposalArguments(item),
            cancellationToken: Token)).StructuredContent);
        Assert.Equal("Built deployment tooling.", proposed.GetProperty("text").GetString());
        Assert.False(proposed.TryGetProperty("sourceText", out _));
        Assert.False(proposed.TryGetProperty("previousText", out _));
        var retried = Assert.IsType<JsonElement>((await writer.CallToolAsync(tailor, ProposalArguments(item),
            cancellationToken: Token)).StructuredContent);
        Assert.Equal(proposed.GetProperty("proposalId").GetGuid(), retried.GetProperty("proposalId").GetGuid());
        Assert.True((await writer.CallToolAsync(tailor, ProposalArguments(item, "tooling"), cancellationToken: Token)).IsError);
        Assert.Equal(draft.Version, (await drafts.ReadAsync(Owner, draft.Id, Token))?.Draft.Version);

        Assert.True(await services.GetRequiredService<IGrants>().RevokeAsync(Owner, grant.Id, Token));
        var revoked = await Assert.ThrowsAsync<HttpRequestException>(() =>
            writer.CallToolAsync(tailor, ProposalArguments(item), cancellationToken: Token).AsTask());
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
    }

}
