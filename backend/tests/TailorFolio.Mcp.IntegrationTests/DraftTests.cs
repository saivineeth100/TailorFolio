using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Npgsql;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Profiles;
using TailorFolio.Application.Proposals;
using TailorFolio.Domain.Matching;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;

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
    public async Task SharedEditorCanArrangeOnlyGrantedItemsAndLosesEditOnDemotion()
    {
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var setup = await SeedAsync(services);
        var owner = fixture.Owner;
        var guest = new Owner(Guid.NewGuid().ToString(), Guid.NewGuid(), "web");
        await fixture.RegisterAsync(guest);
        var member = guest with { Workspace = owner.Workspace };
        var directory = services.GetRequiredService<WorkspaceDirectory>();
        var email = guest.Actor + "@example.invalid";
        Assert.True(await directory.ChangeAsync(owner, email, "Editor", null, Token));
        var second = Guid.NewGuid();
        Assert.NotNull((await services.GetRequiredService<IProfiles>().SaveAsync(owner,
            Profile(second, 0, "Second project."), Token)).Saved);
        var drafts = services.GetRequiredService<IDrafts>();
        var draft = (await drafts.CreateAsync(owner, new CreateDraft(Guid.NewGuid(), "Team", setup.Job,
            [new(setup.Source, 1, ["overview"]), new(second, 1, ["overview"])], [])
        { ExpectedApplicationVersion = 1 }, Token)).Saved!;
        var fields = (await drafts.ReadAsync(owner, draft.Id, Token))!.Fields;
        var order = fields.Select(f => Guid.Parse(f.Target.Item.Value)).Reverse().ToArray();
        var grant = await fixture.GrantAsync(member, [new(Read, draft.Id),
            new("search_evidence", setup.Source, "overview", Application: setup.Job),
            new("search_evidence", second, "overview", Application: setup.Job),
            .. order.Select(item => new Permission("edit_resume", draft.Id, ProposalTarget.ConsentField(item, "overview")))]);
        using var http = fixture.CreateClient("drafts.arrange drafts.read evidence.search", grant: grant, caller: member);
        await using var client = await McpFixture.ConnectAsync(http);
        var request = new ArrangeDelegatedDraft(Guid.NewGuid(), 1, order);
        Assert.True((await client.CallToolAsync("edit_resume", Args("draft", Guid.NewGuid(), request), cancellationToken: Token)).IsError);
        Content(await client.CallToolAsync("edit_resume", Args("draft", draft.Id, request), cancellationToken: Token));
        Assert.Equal(2, (await drafts.ReadAsync(owner, draft.Id, Token))!.Draft.Version);
        Assert.True(await directory.AssignAsync(owner, new(email, draft.Id, "Viewer", null), Token));
        Assert.DoesNotContain(await client.ListToolsAsync(cancellationToken: Token), t => t.Name == "edit_resume");
        Assert.True((await client.CallToolAsync("edit_resume", Args("draft", draft.Id,
            new ArrangeDelegatedDraft(Guid.NewGuid(), 2, order.Reverse().ToArray())), cancellationToken: Token)).IsError);
        Assert.True(await directory.EditRoleAsync(owner, new("Writer", ["Edit"], null), Token));
        Assert.True(await directory.AssignAsync(owner, new(email, draft.Id, "Writer", "Viewer"), Token));
        Assert.Contains(await client.ListToolsAsync(cancellationToken: Token), t => t.Name == "edit_resume");
        Assert.True(await directory.ChangeAsync(owner, email, "Viewer", "Editor", Token));
        Assert.DoesNotContain(await client.ListToolsAsync(cancellationToken: Token), t => t.Name == "edit_resume");
        Assert.True((await client.CallToolAsync("edit_resume", Args("draft", draft.Id,
            new ArrangeDelegatedDraft(Guid.NewGuid(), 2, order.Reverse().ToArray())), cancellationToken: Token)).IsError);
        Assert.True(await directory.ChangeAsync(owner, email, null, "Viewer", Token));
        var denied = await Assert.ThrowsAsync<HttpRequestException>(async () =>
            await client.CallToolAsync(Read, Args("draft", draft.Id), cancellationToken: Token));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Theory]
    [InlineData("2026-07-28")]
    [InlineData("2025-11-25")]
    public async Task CreatesOnePrivateDraftAndRecoversAnOpaqueReceiptWithoutDraftReadConsent(string protocol)
    {
        var owner = fixture.Owner;
        using var scope = host.Services.CreateScope();
        var setup = await SeedAsync(scope.ServiceProvider);
        var grant = await fixture.GrantAsync(owner, [new(Create, setup.Job),
            new("search_evidence", setup.Source, "overview", Application: setup.Job),
            new(Recover, setup.Job, Application: setup.Job)]);
        using var first = fixture.CreateClient("drafts.create drafts.read evidence.search operations.read", grant: grant);
        await using var client = await McpFixture.ConnectAsync(first, protocol);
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

    [Fact]
    public async Task ArrangesItemsAndPinsOnlyACompatibleWorkspaceComponentVersion()
    {
        const string arrange = "edit_resume";
        const string design = "get_resume_design";
        const string validate = "validate_resume";
        var owner = fixture.Owner;
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var setup = await SeedAsync(services);
        var second = Guid.NewGuid();
        Assert.NotNull((await services.GetRequiredService<IProfiles>().SaveAsync(owner,
            Profile(second, 0, "Built internal dashboards."), Token)).Saved);
        var component = Guid.NewGuid();
        var components = services.GetRequiredService<ICustomComponents>();
        var definition = JsonSerializer.Deserialize<JsonElement>("""
            {"schemaVersion":1,"name":"Project overview","recordKind":"project",
             "blocks":[{"id":"text","version":1,"slots":{"text":{"field":"overview"}}}]}
            """);
        Assert.NotNull((await components.SaveAsync(owner, component, new(Guid.NewGuid(), 0, definition), Token)).Saved);
        var foreign = new Owner(Guid.NewGuid().ToString(), Guid.NewGuid(), "web");
        await fixture.RegisterAsync(foreign);
        var foreignComponent = Guid.NewGuid();
        Assert.NotNull((await components.SaveAsync(foreign, foreignComponent, new(Guid.NewGuid(), 0, definition), Token)).Saved);

        var grant = await fixture.GrantAsync(owner, [new(Create, setup.Job), Permission.Catalog,
            new("search_evidence", setup.Source, "overview", Application: setup.Job),
            new("search_evidence", second, "overview", Application: setup.Job),
            new(Read, setup.Job, Application: setup.Job),
            new(arrange, setup.Job, "arrange", Application: setup.Job),
            new(design, setup.Job, Application: setup.Job),
            new(validate, setup.Job, Application: setup.Job),
            new(Recover, setup.Job, Application: setup.Job)]);
        using var http = fixture.CreateClient("catalog.read drafts.arrange drafts.create drafts.read evidence.search operations.read", grant: grant);
        await using var client = await McpFixture.ConnectAsync(http);
        var create = new CreateDelegatedDraft(Guid.NewGuid(), setup.Job, 1, "Platform draft",
            [new(setup.Source, 1, ["overview"]), new(second, 1, ["overview"])]);
        var draft = Content(await client.CallToolAsync(Create, Args("request", create), cancellationToken: Token))
            .GetProperty("draft").GetProperty("id").GetGuid();
        var view = Content(await client.CallToolAsync(Read, Args("draft", draft), cancellationToken: Token));
        var order = view.GetProperty("fields").EnumerateArray().Select(field => field.GetProperty("item").GetGuid()).ToArray();
        Assert.Equal(2, order.Length);
        Guid[] reversed = [order[1], order[0]];
        var pin = new PlaceDraftComponent(order[0], component.ToString(), 1);
        var request = new ArrangeDelegatedDraft(Guid.NewGuid(), 1, reversed, pin);
        var badRequests = new[]
        {
            request with { Component = pin with { Version = 2 } },
            request with { Component = pin with { Component = foreignComponent.ToString() } },
            request with { ItemOrder = [order[0], order[0]] }
        };
        foreach (var denied in badRequests)
            Assert.True((await client.CallToolAsync(arrange, Args("draft", draft, denied), cancellationToken: Token)).IsError);

        var result = Content(await client.CallToolAsync(arrange, Args("draft", draft, request), cancellationToken: Token));
        Assert.Equal(2, result.GetProperty("draft").GetProperty("version").GetInt32());
        var operation = result.GetProperty("operationId").GetGuid();
        Assert.Equal(operation, Content(await client.CallToolAsync(arrange, Args("draft", draft, request), cancellationToken: Token))
            .GetProperty("operationId").GetGuid());
        Assert.Equal(operation, Content(await client.CallToolAsync(Recover, Args("operation", operation), cancellationToken: Token))
            .GetProperty("operationId").GetGuid());
        Assert.Equal(reversed, Content(await client.CallToolAsync(Read, Args("draft", draft), cancellationToken: Token))
            .GetProperty("fields").EnumerateArray().Select(field => field.GetProperty("item").GetGuid()));
        var saved = Content(await client.CallToolAsync(design, Args("draft", draft), cancellationToken: Token));
        Assert.Equal(1, saved.GetProperty("designVersion").GetInt32());
        var placement = Assert.Single(saved.GetProperty("placements").EnumerateArray(),
            row => row.GetProperty("item").GetGuid() == order[0]);
        Assert.Equal(component.ToString(), placement.GetProperty("component").GetString());
        Assert.Equal(1, placement.GetProperty("version").GetInt32());
        Assert.True(placement.GetProperty("active").GetBoolean());
        Assert.True(Content(await client.CallToolAsync(validate, Args("draft", draft), cancellationToken: Token))
            .GetProperty("valid").GetBoolean());

        var reorder = new ArrangeDelegatedDraft(Guid.NewGuid(), 2, order);
        Assert.True((await client.CallToolAsync(arrange, Args("draft", draft, reorder with { ExpectedVersion = 1 }),
            cancellationToken: Token)).IsError);
        Assert.Equal(3, Content(await client.CallToolAsync(arrange, Args("draft", draft, reorder), cancellationToken: Token))
            .GetProperty("draft").GetProperty("version").GetInt32());
        var rearranged = Content(await client.CallToolAsync(design, Args("draft", draft), cancellationToken: Token));
        Assert.Equal(2, rearranged.GetProperty("designVersion").GetInt32());
        Assert.Equal(order, rearranged.GetProperty("placements").EnumerateArray().Select(entry => entry.GetProperty("item").GetGuid()));

        var drafts = services.GetRequiredService<IDrafts>();
        Assert.NotNull((await drafts.EditAsync(owner, draft, new(Guid.NewGuid(), 3,
            [new("lock", order[0], "overview")]), Token)).Saved);
        var reorderLocked = new ArrangeDelegatedDraft(Guid.NewGuid(), 4, reversed);
        var replaceLocked = new ArrangeDelegatedDraft(Guid.NewGuid(), 4, Component: pin with
        {
            Placement = placement.GetProperty("placement").GetString()
        });
        foreach (var denied in new[] { reorderLocked, replaceLocked })
            Assert.True((await client.CallToolAsync(arrange, Args("draft", draft, denied), cancellationToken: Token)).IsError);
        Assert.Equal(4, (await drafts.ReadAsync(owner, draft, Token))!.Draft.Version);
    }

    [Fact]
    public async Task ForksOnlyAnExplicitlyGrantedParentAndPreservesLocks()
    {
        const string fork = "fork_resume";
        var owner = fixture.Owner;
        using var scope = host.Services.CreateScope();
        var setup = await SeedAsync(scope.ServiceProvider);
        var drafts = scope.ServiceProvider.GetRequiredService<IDrafts>();
        var parent = Assert.IsType<DraftReference>((await drafts.CreateAsync(owner, new(Guid.NewGuid(), "Parent",
            setup.Job, [new(setup.Source, 1, ["overview"])], []), Token)).Saved);
        var parentItem = Guid.Parse(Assert.Single((await drafts.ReadAsync(owner, parent.Id, Token))!.Fields).Target.Item.Value);
        Assert.NotNull((await drafts.EditAsync(owner, parent.Id, new(Guid.NewGuid(), 1,
            [new("lock", parentItem, "overview")]), Token)).Saved);
        var restricted = Assert.IsType<DraftReference>((await drafts.CreateAsync(owner, new(Guid.NewGuid(), "Restricted",
            setup.Job, [new(setup.Restricted, 1, ["overview"])], []), Token)).Saved);
        var unrelated = Assert.IsType<DraftReference>((await drafts.CreateAsync(owner, new(Guid.NewGuid(), "Unrelated",
            setup.Job, [new(setup.Source, 1, ["overview"])], []), Token)).Saved);
        var grant = await fixture.GrantAsync(owner, [new(fork, parent.Id), new(fork, restricted.Id),
            new(Read, parent.Id), new(Read, restricted.Id), new(Read, unrelated.Id), new(Read, setup.Job, Application: setup.Job),
            new("search_evidence", setup.Source, "overview", Application: setup.Job),
            new("search_evidence", setup.Restricted, "overview", Application: setup.Job)]);
        using var http = fixture.CreateClient("drafts.create drafts.read evidence.search", grant: grant);
        await using var client = await McpFixture.ConnectAsync(http);
        var request = new ForkDraft(Guid.NewGuid(), "Fork", 2);
        foreach (var denied in new[] { restricted.Id, unrelated.Id })
            Assert.True((await client.CallToolAsync(fork, Args("parent", denied, request with { ExpectedVersion = 1 }),
                cancellationToken: Token)).IsError);

        var receipt = Content(await client.CallToolAsync(fork, Args("parent", parent.Id, request), cancellationToken: Token));
        var child = receipt.GetProperty("draft").GetProperty("id").GetGuid();
        Assert.NotEqual(parent.Id, child);
        Assert.Equal(receipt.GetProperty("operationId").GetGuid(),
            Content(await client.CallToolAsync(fork, Args("parent", parent.Id, request), cancellationToken: Token))
                .GetProperty("operationId").GetGuid());
        var childView = Content(await client.CallToolAsync(Read, Args("draft", child), cancellationToken: Token));
        var copied = Assert.Single(childView.GetProperty("fields").EnumerateArray());
        Assert.NotEqual(parentItem, copied.GetProperty("item").GetGuid());
        Assert.Equal(setup.Source, copied.GetProperty("record").GetGuid());
        Assert.True(copied.GetProperty("locked").GetBoolean());
        Assert.Equal(4, (await drafts.ListAsync(owner, null, Token))!.Count);
    }

    [Theory]
    [InlineData("revoke", "NOT_FOUND")]
    [InlineData("role", "NOT_FOUND")]
    [InlineData("deadline", "PROVIDER_TIMEOUT")]
    [InlineData("provider", "PROVIDER_TIMEOUT")]
    public async Task ProposalStopsAtTheProviderBoundaryAndLeavesNoPendingWording(string stop, string code)
    {
        const string tailor = "tailor_resume";
        const string secret = "Synthetic provider credential canary.";
        const string wording = "Private draft wording canary.";
        var owner = fixture.Owner;
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var setup = await SeedAsync(services);
        var drafts = services.GetRequiredService<IDrafts>();
        var saved = Assert.IsType<DraftReference>((await drafts.CreateAsync(owner, new(Guid.NewGuid(), "Safety",
            setup.Job, [new(setup.Source, 1, ["overview"])], []), Token)).Saved);
        var field = Assert.Single((await drafts.ReadAsync(owner, saved.Id, Token))!.Fields);
        var item = Guid.Parse(field.Target.Item.Value);
        var edited = Assert.IsType<DraftReference>((await drafts.EditAsync(owner, saved.Id, new(Guid.NewGuid(),
            saved.Version, [new("replace", item, "overview", wording)]), Token)).Saved);
        var grant = await fixture.GrantAsync(owner, [Permission.Catalog,
            new(tailor, saved.Id, ProposalTarget.ConsentField(item, "overview"), Application: setup.Job)]);
        var provider = new CapturingRewriter(stop == "provider" ? secret : null);
        await using var app = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IFieldRewriter>();
            services.AddSingleton<IFieldRewriter>(provider);
        }));
        using var catalogHttp = fixture.CreateClient("catalog.read", grant: grant, app: app);
        await using var catalog = await McpFixture.ConnectAsync(catalogHttp);
        var request = new RequestProposal(Guid.NewGuid(), item, "overview", new("tooling", "concise", 5, "en"));
        var args = Args("draft", saved.Id, request);
        Assert.DoesNotContain(await catalog.ListToolsAsync(cancellationToken: Token), tool => tool.Name == tailor);
        Assert.True((await catalog.CallToolAsync(tailor, args, cancellationToken: Token)).IsError);
        Assert.False(provider.Dispatch.IsCompleted);

        using var http = fixture.CreateClient("proposals.create", grant: grant, app: app);
        await using var client = await McpFixture.ConnectAsync(http);
        var call = client.CallToolAsync(tailor, args, cancellationToken: Token).AsTask();
        var outbound = await provider.Dispatch.WaitAsync(TimeSpan.FromSeconds(10), Token);
        Assert.Equal(new RewriteSource("overview", 1, SourceText), outbound.Source);
        Assert.Equal(request.Intent, outbound.Intent);
        var serialized = JsonSerializer.Serialize(outbound);
        foreach (var value in new[] { wording, owner.Actor, owner.Workspace.ToString(), saved.Id.ToString(),
            setup.Source.ToString(), setup.Job.ToString(), grant.Id.ToString() })
            Assert.False(serialized.Contains(value, StringComparison.OrdinalIgnoreCase));

        if (stop == "revoke")
            Assert.True(await services.GetRequiredService<IGrants>().RevokeAsync(owner, grant.Id, Token));
        if (stop == "role")
        {
            var users = services.GetRequiredService<UserManager<IdentityUser>>();
            var user = Assert.IsType<IdentityUser>(await users.FindByIdAsync(owner.Actor));
            Assert.True((await users.RemoveFromRoleAsync(user, "User")).Succeeded);
        }

        var failed = await call.WaitAsync(TimeSpan.FromSeconds(25), Token);
        Assert.True(failed.IsError);
        var error = Assert.Single(failed.Content.OfType<TextContentBlock>()).Text;
        Assert.Contains(code, error, StringComparison.Ordinal);
        Assert.False(error.Contains(secret, StringComparison.Ordinal));
        Assert.False(error.Contains(SourceText, StringComparison.Ordinal));
        Assert.False(error.Contains(wording, StringComparison.Ordinal));
        Assert.Null(failed.StructuredContent);
        if (stop != "provider")
            Assert.True(provider.Canceled.IsCompletedSuccessfully);
        if (stop is "revoke" or "role")
        {
            var denied = await Assert.ThrowsAsync<HttpRequestException>(() =>
                client.CallToolAsync(tailor, args, cancellationToken: Token).AsTask());
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }
        Assert.Equal(1, provider.Calls);
        if (stop != "role")
            Assert.Equal(edited.Version, (await drafts.ReadAsync(owner, saved.Id, Token))!.Draft.Version);
        var db = services.GetRequiredService<AccountContext>();
        await using var tx = await db.Database.BeginTransactionAsync(Token);
        await db.SetOwnerAsync(owner.Actor, Token);
        Assert.Empty(await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" FROM "DraftProposals" WHERE "WorkspaceId" = {owner.Workspace} AND "DraftId" = {saved.Id}
            """).ToArrayAsync(Token));
    }

    private sealed class CapturingRewriter(string? error) : IFieldRewriter
    {
        private readonly TaskCompletionSource<RewriteRequest> dispatch = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource canceled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int calls;
        public Task<RewriteRequest> Dispatch => dispatch.Task;
        public Task Canceled => canceled.Task;
        public int Calls => Volatile.Read(ref calls);

        public async Task<RewriteResponse> RewriteAsync(RewriteRequest request, CancellationToken token)
        {
            Interlocked.Increment(ref calls);
            dispatch.TrySetResult(request);
            if (error is not null) throw new TimeoutException(error);
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                throw new InvalidOperationException("The provider should wait for cancellation.");
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                canceled.TrySetResult();
                throw;
            }
        }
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

    private static Dictionary<string, object?> Args(string key, object value, object? request = null)
    {
        var args = new Dictionary<string, object?> { [key] = value };
        if (request is not null) args.Add("request", request);
        return args;
    }

    private static JsonElement Content(CallToolResult result)
    {
        Assert.False(result.IsError is true, string.Join(" ", result.Content.OfType<TextContentBlock>().Select(text => text.Text)));
        return Assert.IsType<JsonElement>(result.StructuredContent);
    }
}
