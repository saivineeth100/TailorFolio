using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Npgsql;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Profiles;
using TailorFolio.Domain.Matching;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Mcp.IntegrationTests;

public sealed class DraftTests(IntegrationHost host)
{
    private const string Create = "create_resume";
    private const string Read = "get_resume";
    private const string Recover = "get_operation";
    private const string SourceText = "Built deployment tooling for two teams.";
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly McpFixture fixture = new(host);

    [Fact]
    public async Task CreatesOnePrivateDraftAndRecoversAnOpaqueReceiptWithoutDraftReadConsent()
    {
        var owner = fixture.Owner;
        using var scope = host.Services.CreateScope();
        var setup = await SeedAsync(scope.ServiceProvider);
        var grant = await fixture.GrantAsync(owner, [new(Create, setup.Job),
            new("search_evidence", setup.Source, "overview", Application: setup.Job),
            new(Recover, setup.Job, Application: setup.Job)]);
        using var first = fixture.CreateClient("drafts.create drafts.read evidence.search operations.read", grant: grant);
        await using var client = await McpFixture.ConnectAsync(first);
        var connection = scope.ServiceProvider.GetRequiredService<AccountContext>().Database.GetConnectionString();
        var unpooled = new NpgsqlConnectionStringBuilder(connection) { Pooling = false };
        await using var retryContext = new AccountContext(new DbContextOptionsBuilder<AccountContext>()
            .UseNpgsql(unpooled.ConnectionString).Options);
        var retryStore = new GrantStore(retryContext, TimeProvider.System,
            new(IntegrationHost.Issuer, IntegrationHost.Resource), new DraftStore(retryContext, TimeProvider.System));
        var caller = new Delegation(owner with { Client = grant.Consent.Client }, grant.Id, grant.Version,
            grant.Consent.Expires, ["drafts.create", "evidence.search", "operations.read"]);
        Assert.Equal(new[] { Create, Recover, "search_evidence" },
            (await client.ListToolsAsync(cancellationToken: Token)).Select(tool => tool.Name).Order(StringComparer.Ordinal));

        var key = Guid.NewGuid();
        var request = new CreateDelegatedDraft(key, setup.Job, 1, "Platform draft", [new(setup.Source, 1, ["overview"])]);
        var call = client.CallToolAsync(Create, Args("request", request), cancellationToken: Token).AsTask();
        var race = retryStore.CreateAsync(caller, request, Token);
        await Task.WhenAll(call, race);
        var receipt = Content(await call);
        var operation = receipt.GetProperty("operationId").GetGuid();
        Assert.Equal(operation, Assert.IsType<DraftOperation>((await race).Operation).OperationId);
        Assert.Equal(operation, Content(await client.CallToolAsync(Create, Args("request", request), cancellationToken: Token))
            .GetProperty("operationId").GetGuid());
        Assert.Equal("completed", receipt.GetProperty("state").GetString());
        Assert.False(receipt.TryGetProperty("draft", out _));
        Assert.False(Content(await client.CallToolAsync(Recover, Args("operation", operation), cancellationToken: Token))
            .TryGetProperty("draft", out _));

        var drafts = scope.ServiceProvider.GetRequiredService<IDrafts>();
        var saved = Assert.Single((await drafts.ListAsync(owner, null, Token))!);
        Assert.NotEqual(operation, saved.Id);
        var snapshot = Assert.IsType<DraftSnapshot>(await drafts.ReadAsync(owner, saved.Id, Token));
        Assert.Equal(SourceText, Assert.Single(snapshot.Fields).Text);
        Assert.True((await client.CallToolAsync(Read, Args("draft", saved.Id), cancellationToken: Token)).IsError);
        Assert.True((await client.CallToolAsync(Create, Args("request", request with { Title = "Changed title" }),
            cancellationToken: Token)).IsError);

        var grants = scope.ServiceProvider.GetRequiredService<IGrants>();
        Assert.True(await grants.RevokeAsync(owner, grant.Id, Token));
        var revoked = await Assert.ThrowsAsync<HttpRequestException>(() => client.CallToolAsync(
            Recover, Args("operation", operation), cancellationToken: Token).AsTask());
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        Assert.NotNull(await drafts.ReadAsync(owner, saved.Id, Token));
    }

    [Fact]
    public async Task ApplicationScopedReadsOnlyExposeThisGrantsDraftsAndCurrentlyPermittedWording()
    {
        var owner = fixture.Owner;
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var setup = await SeedAsync(services);
        var drafts = services.GetRequiredService<IDrafts>();
        var existing = Assert.IsType<DraftReference>((await drafts.CreateAsync(owner, new(Guid.NewGuid(), "Older",
            setup.Job, [new(setup.Source, 1, ["overview", "name"])], ["Owner-only wording"]), Token)).Saved);
        var grant = await fixture.GrantAsync(owner, [new(Create, setup.Job),
            new("search_evidence", setup.Source, "overview", Application: setup.Job),
            new("search_evidence", setup.Restricted, "overview", Application: setup.Job),
            new(Read, setup.Job, Application: setup.Job),
            new(Recover, setup.Job, Application: setup.Job)]);
        const string scopes = "drafts.create drafts.read evidence.search operations.read";
        using var http = fixture.CreateClient(scopes, grant: grant);
        await using var client = await McpFixture.ConnectAsync(http);
        Assert.True((await client.CallToolAsync(Read, Args("draft", existing.Id), cancellationToken: Token)).IsError);

        var key = Guid.NewGuid();
        var request = new CreateDelegatedDraft(key, setup.Job, 1, "Platform draft", [new(setup.Source, 1, ["overview"])]);
        var unauthorized = request with { Selections = [new(setup.Source, 1, ["overview", "name"])] };
        var manualOnly = request with { Selections = [new(setup.Restricted, 1, ["overview"])] };
        var stale = request with { Selections = [new(setup.Source, 2, ["overview"])] };
        foreach (var denied in new[] { unauthorized, manualOnly, stale })
            Assert.True((await client.CallToolAsync(Create, Args("request", denied), cancellationToken: Token)).IsError);
        var extra = new
        {
            request.RequestId,
            request.Application,
            request.ExpectedApplicationVersion,
            request.Title,
            request.Selections,
            originalText = new[] { "Text outside the approved fields." }
        };
        Assert.True((await client.CallToolAsync(Create, Args("request", extra), cancellationToken: Token)).IsError);
        Assert.Single((await drafts.ListAsync(owner, null, Token))!);

        var receipt = Content(await client.CallToolAsync(Create, Args("request", request), cancellationToken: Token));
        var operation = receipt.GetProperty("operationId").GetGuid();
        var draft = receipt.GetProperty("draft").GetProperty("id").GetGuid();
        var view = Content(await client.CallToolAsync(Read, Args("draft", draft), cancellationToken: Token));
        var field = Assert.Single(view.GetProperty("fields").EnumerateArray());
        Assert.Equal(SourceText, field.GetProperty("text").GetString());
        var item = field.GetProperty("item").GetGuid();
        var edit = new EditDraft(Guid.NewGuid(), 1, [new("replace", item, "overview", "Owner draft-only wording.")]);
        Assert.NotNull((await drafts.EditAsync(owner, draft, edit, Token)).Saved);
        var afterEdit = Content(await client.CallToolAsync(Read, Args("draft", draft), cancellationToken: Token));
        Assert.Equal(SourceText, Assert.Single(afterEdit.GetProperty("fields").EnumerateArray()).GetProperty("text").GetString());
        Assert.Equal(2, afterEdit.GetProperty("draft").GetProperty("version").GetInt32());

        var corrected = Profile(setup.Source, 1, "Built deployment tooling for one team.");
        Assert.NotNull((await services.GetRequiredService<IProfiles>().SaveAsync(owner, corrected, Token)).Saved);
        var afterCorrection = Content(await client.CallToolAsync(Read, Args("draft", draft), cancellationToken: Token));
        var changed = Assert.Single(afterCorrection.GetProperty("fields").EnumerateArray());
        Assert.True(changed.GetProperty("sourceChanged").GetBoolean());
        Assert.Equal(JsonValueKind.Null, changed.GetProperty("text").ValueKind);

        var otherGrant = await fixture.GrantAsync(owner, [new(Read, setup.Job, Application: setup.Job),
            new(Recover, setup.Job, Application: setup.Job)]);
        using var otherHttp = fixture.CreateClient(scopes, grant: otherGrant);
        await using var other = await McpFixture.ConnectAsync(otherHttp);
        Assert.True((await other.CallToolAsync(Read, Args("draft", draft), cancellationToken: Token)).IsError);
        Assert.True((await other.CallToolAsync(Recover, Args("operation", operation), cancellationToken: Token)).IsError);
    }

    private async Task<(Guid Job, Guid Source, Guid Restricted)> SeedAsync(IServiceProvider services)
    {
        var owner = fixture.Owner;
        await fixture.RegisterAsync(owner);
        var job = new Job(Guid.NewGuid(), "Platform role", "Engineer", new(2026, 12, 19), null, null, []);
        Assert.Equal(1, (await services.GetRequiredService<IMatchingContext>().SaveJobAsync(owner,
            new(Guid.NewGuid(), 0, job), Token)).Version);
        var source = Guid.NewGuid();
        var restricted = Guid.NewGuid();
        var profiles = services.GetRequiredService<IProfiles>();
        Assert.NotNull((await profiles.SaveAsync(owner, Profile(source, 0, SourceText), Token)).Saved);
        Assert.NotNull((await profiles.SaveAsync(owner,
            Profile(restricted, 0, "Manual-only tool.") with { ManualOnly = true }, Token)).Saved);
        return (job.Id, source, restricted);
    }

    private static ProfileEdit Profile(Guid record, int version, string text) =>
        new(Guid.NewGuid(), record, version, RecordKind.Project,
            [new("overview", text, Visibility.Eligible), new("name", "Deployment", Visibility.Eligible)]);

    private static Dictionary<string, object?> Args(string key, object value) => new() { [key] = value };

    private static JsonElement Content(CallToolResult result)
    {
        Assert.False(result.IsError is true, string.Join(" ", result.Content.OfType<TextContentBlock>().Select(text => text.Text)));
        return Assert.IsType<JsonElement>(result.StructuredContent);
    }
}
