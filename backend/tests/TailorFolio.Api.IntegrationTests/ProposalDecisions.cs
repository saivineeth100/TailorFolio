using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Profiles;
using TailorFolio.Application.Proposals;
using TailorFolio.Domain.Matching;
using TailorFolio.Domain.Profiles;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class ProposalDecisions(IntegrationHost host)
{
    private const string Source = "I built deployment tooling for two teams.";
    private const string Candidate = "Built deployment tooling for two teams.";
    private const string Previous = "Deployment tooling for two teams.";
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly RewriteIntent Intent = new("deployment tooling", "concise", 12, "en");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task ProviderTimeoutReturnsASafeErrorAndSameRequestCanBeRetried()
    {
        const string canary = "Synthetic timeout credential canary.";
        using var log = new PrivacyLog([canary, Source, Previous]);
        await using var app = host.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(log));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IFieldRewriter>();
                services.AddSingleton<IFieldRewriter>(new OneTimeout(canary));
            });
        });
        using var client = Accounts.Client(app);
        var owner = await new Operations(host).Register(client);
        using var scope = app.Services.CreateScope();
        var setup = await SeedAsync(scope.ServiceProvider, owner);
        var url = $"/v1/workspaces/{owner.Workspace}/resumes/{setup.Draft}/suggestions";
        var request = new RequestProposal(Guid.NewGuid(), setup.Item, "overview", Intent);
        using var response = await client.PostAsJsonAsync(url, request, Web, Token);
        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync(Token);
        Assert.Contains("PROVIDER_TIMEOUT", body, StringComparison.Ordinal);
        foreach (var secret in new[] { canary, Source, Previous })
            Assert.False(body.Contains(secret, StringComparison.Ordinal));
        Assert.False(log.Exposed);

        var retry = await PostAsync<ProposalReview>(client, url, request);
        Assert.Equal(Candidate, retry.Text);
        Assert.Equal(retry, await PostAsync<ProposalReview>(client, url, request));
        Assert.False(log.Exposed);
    }

    private sealed class OneTimeout(string canary) : IFieldRewriter
    {
        private readonly LocalFieldRewriter fallback = new();
        private int calls;

        public Task<RewriteResponse> RewriteAsync(RewriteRequest request, CancellationToken token) =>
            Interlocked.Increment(ref calls) == 1
                ? Task.FromException<RewriteResponse>(new TimeoutException(canary))
                : fallback.RewriteAsync(request, token);
    }

    [Fact]
    public async Task OwnerReviewsIndependentProposalsAndCanUndoAndReuseAcceptedWording()
    {
        using var client = Accounts.Client(host);
        var owner = await new Operations(host).Register(client);
        using var scope = host.Services.CreateScope();
        var setup = await SeedAsync(scope.ServiceProvider, owner);
        var collection = $"/v1/workspaces/{owner.Workspace}/resumes/{setup.Draft}";
        var url = collection + "/suggestions";
        var drafts = scope.ServiceProvider.GetRequiredService<IDrafts>();
        var request = new RequestProposal(Guid.NewGuid(), setup.Item, "overview", Intent);
        var submissions = await Task.WhenAll(PostAsync<ProposalReview>(client, url, request),
            PostAsync<ProposalReview>(client, url, request));
        var first = submissions[0];
        Assert.Equal(first, submissions[1]);
        using var conflict = await client.PostAsJsonAsync(url, request with { Intent = Intent with { MaxWords = 10 } }, Web, Token);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(ProposalState.Pending, first.State);
        Assert.Equal(Source, first.SourceText);
        Assert.Equal(Previous, first.PreviousText);
        Assert.Equal(Candidate, first.Text);
        Assert.Equal(first, await client.GetFromJsonAsync<ProposalReview>($"{url}/{first.Id}", Web, Token));
        var second = await PostAsync<ProposalReview>(client, url, new RequestProposal(Guid.NewGuid(), setup.Other, "overview",
            new("concision", "concise", 12, "en")));
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal("Maintained the internal dashboard.", second.Text);
        Assert.Equal(Previous, await Replacement(drafts, owner, setup.Draft, setup.Item));

        var accept = new DecideProposal(Guid.NewGuid(), 2, "accept");
        var decisions = await Task.WhenAll(PostAsync<ProposalDecision>(client, $"{url}/{first.Id}/decision", accept),
            PostAsync<ProposalDecision>(client, $"{url}/{first.Id}/decision", accept));
        Assert.Equal(3, decisions[0].DraftVersion);
        Assert.Equal(decisions[0], decisions[1]);
        Assert.Equal(Candidate, await Replacement(drafts, owner, setup.Draft, setup.Item));
        Assert.Null(await Replacement(drafts, owner, setup.Draft, setup.Other));
        var stale = Assert.IsType<ProposalReview>(await client.GetFromJsonAsync<ProposalReview>($"{url}/{second.Id}", Web, Token));
        Assert.True(stale.NeedsRefresh);
        Assert.Null(stale.Text);
        Assert.Equal(3, (await PostAsync<ProposalDecision>(client, $"{url}/{second.Id}/decision",
            new DecideProposal(Guid.NewGuid(), 3, "reject"))).DraftVersion);
        Assert.Equal(ProposalState.Rejected,
            (await client.GetFromJsonAsync<ProposalReview>($"{url}/{second.Id}", Web, Token))?.State);
        Assert.Equal(3, (await PostAsync<ProposalDecision>(client, $"{url}/{second.Id}/decision",
            new DecideProposal(Guid.NewGuid(), 3, "undo"))).DraftVersion);
        Assert.Equal(ProposalState.Pending,
            (await client.GetFromJsonAsync<ProposalReview>($"{url}/{second.Id}", Web, Token))?.State);

        Assert.Equal(4, (await PostAsync<ProposalDecision>(client, $"{url}/{first.Id}/decision",
            new DecideProposal(Guid.NewGuid(), 3, "undo"))).DraftVersion);
        Assert.Equal(ProposalState.Undone,
            (await client.GetFromJsonAsync<ProposalReview>($"{url}/{first.Id}", Web, Token))?.State);
        Assert.Equal(Previous, await Replacement(drafts, owner, setup.Draft, setup.Item));

        var fork = Assert.IsType<DraftReference>((await drafts.ForkAsync(owner, setup.Draft,
            new(Guid.NewGuid(), "Sibling", 4), Token)).Saved);
        var again = await PostAsync<ProposalReview>(client, url, request with { RequestId = Guid.NewGuid() });
        Assert.Equal(5, (await PostAsync<ProposalDecision>(client, $"{url}/{again.Id}/decision",
            new DecideProposal(Guid.NewGuid(), 4, "accept"))).DraftVersion);
        var option = Guid.NewGuid();
        Assert.NotNull((await drafts.EditAsync(owner, setup.Draft, new(Guid.NewGuid(), 5,
            [new("save-option", setup.Item, "overview", "Deployment experience", option)]), Token)).Saved);
        var forkSnapshot = Assert.IsType<DraftSnapshot>(await drafts.ReadAsync(owner, fork.Id, Token));
        var forkTarget = Assert.Single(forkSnapshot.Fields, f => f.Replacement == Previous).Target;
        var forkItem = Guid.Parse(forkTarget.Item.Value);
        Assert.Equal(Candidate, Assert.Single((await drafts.OptionsAsync(owner, fork.Id, forkItem, "overview", null, Token))!).Text);
        Assert.NotNull((await drafts.EditAsync(owner, fork.Id, new(Guid.NewGuid(), fork.Version,
            [new("apply-option", forkItem, "overview", Option: option)]), Token)).Saved);
        Assert.Equal(Candidate, await Replacement(drafts, owner, fork.Id, forkItem));

        using var stranger = Accounts.Client(host);
        var otherOwner = await new Operations(host).Register(stranger);
        using var denied = await stranger.GetAsync($"/v1/workspaces/{otherOwner.Workspace}/resumes/{setup.Draft}/suggestions/{again.Id}", Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
    }

    [Theory]
    [InlineData("grant")]
    [InlineData("source")]
    [InlineData("lock")]
    public async Task AcceptanceRechecksDelegatedProposalsAndWithholdsStaleText(string change)
    {
        using var client = Accounts.Client(host);
        var owner = await new Operations(host).Register(client);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var setup = await SeedAsync(services, owner);
        var grants = services.GetRequiredService<IGrants>();
        var drafts = services.GetRequiredService<IDrafts>();
        var store = services.GetRequiredService<IProposalStore>();
        var workflow = services.GetRequiredService<ProposalWorkflow>();
        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        var grant = Assert.IsType<Grant>(await grants.ApproveAsync(owner, new(Guid.NewGuid(), "proposal-client", expires,
            [new("tailor_resume", setup.Draft, ProposalTarget.ConsentField(setup.Item, "overview"), Application: setup.Job)]), Token));
        var delegated = owner with { Client = "proposal-client" };
        var caller = new ProposalCaller(delegated, new(delegated, grant.Id, grant.Version, expires, ["proposals.create"]));
        var request = new RequestProposal(Guid.NewGuid(), setup.Item, "overview", Intent);
        var generated = Assert.IsType<ProposalReview>((await workflow.SubmitAsync(caller, setup.Draft, request, Token)).Proposal);
        Assert.Equal(Candidate, generated.Text);
        Assert.Null(generated.PreviousText);
        Assert.Null(generated.SourceText);
        Assert.Equal(Previous, (await store.ReviewAsync(owner, setup.Draft, generated.Id, Token)).Proposal?.PreviousText);
        var decision = new DecideProposal(Guid.NewGuid(), 2, "accept");
        Assert.Equal("NOT_FOUND", (await store.DecideAsync(delegated, setup.Draft, generated.Id, decision, Token)).Error);

        switch (change)
        {
            case "grant":
                Assert.True(await grants.RevokeAsync(owner, grant.Id, Token));
                Assert.Equal("NOT_FOUND", (await workflow.SubmitAsync(caller, setup.Draft, request, Token)).Error);
                break;
            case "source":
                var profiles = services.GetRequiredService<IProfiles>();
                Assert.NotNull((await profiles.SaveAsync(owner, new(Guid.NewGuid(), setup.Record, 1, RecordKind.Project,
                    [new("overview", "I built deployment tooling for one team.", Visibility.Eligible)]), Token)).Saved);
                break;
            case "lock":
                Assert.NotNull((await drafts.EditAsync(owner, setup.Draft,
                    new(Guid.NewGuid(), 2, [new("lock", setup.Item, "overview")]), Token)).Saved);
                decision = decision with { ExpectedDraftVersion = 3 };
                break;
        }

        var stale = Assert.IsType<ProposalReview>((await store.ReviewAsync(owner, setup.Draft, generated.Id, Token)).Proposal);
        Assert.True(stale.NeedsRefresh);
        Assert.Null(stale.Text);
        Assert.Null(stale.SourceText);
        Assert.Equal("REVIEW_REQUIRED", (await store.DecideAsync(owner, setup.Draft, generated.Id, decision, Token)).Error);
        Assert.Equal(Previous, await Replacement(drafts, owner, setup.Draft, setup.Item));
    }

    private sealed record Seed(Guid Draft, Guid Item, Guid Other, Guid Job, Guid Record);

    private static async Task<Seed> SeedAsync(IServiceProvider services, Owner owner)
    {
        var jobs = services.GetRequiredService<IMatchingContext>();
        var profiles = services.GetRequiredService<IProfiles>();
        var drafts = services.GetRequiredService<IDrafts>();
        var job = new Job(Guid.NewGuid(), "Proposal", "Engineer", new(2026, 12, 19), null, null, []);
        Assert.Equal(1, (await jobs.SaveJobAsync(owner, new(Guid.NewGuid(), 0, job), Token)).Version);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        ProfileEdit Profile(Guid id, string text) =>
            new(Guid.NewGuid(), id, 0, RecordKind.Project, [new("overview", text, Visibility.Eligible)]);
        Assert.NotNull((await profiles.SaveAsync(owner, Profile(first, Source), Token)).Saved);
        Assert.NotNull((await profiles.SaveAsync(owner, Profile(second, "I maintained the internal dashboard."), Token)).Saved);
        var draft = Assert.IsType<DraftReference>((await drafts.CreateAsync(owner, new(Guid.NewGuid(), "Proposal", job.Id,
            [new(first, 1, ["overview"]), new(second, 1, ["overview"])], []), Token)).Saved);
        var snapshot = Assert.IsType<DraftSnapshot>(await drafts.ReadAsync(owner, draft.Id, Token));
        var item = Guid.Parse(Assert.Single(snapshot.Fields, f => f.Text == Source).Target.Item.Value);
        var other = Guid.Parse(Assert.Single(snapshot.Fields, f => f.Text != Source).Target.Item.Value);
        Assert.Equal(2, (await drafts.EditAsync(owner, draft.Id,
            new(Guid.NewGuid(), 1, [new("replace", item, "overview", Previous)]), Token)).Saved?.Version);
        return new(draft.Id, item, other, job.Id, first);
    }

    private static async Task<string?> Replacement(IDrafts drafts, Owner owner, Guid draft, Guid item)
    {
        var snapshot = Assert.IsType<DraftSnapshot>(await drafts.ReadAsync(owner, draft, Token));
        return Assert.Single(snapshot.Fields, f => f.Target.Item.Value == item.ToString()).Replacement;
    }

    private static async Task<T> PostAsync<T>(HttpClient client, string path, object request)
    {
        using var response = await client.PostAsJsonAsync(path, request, Web, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>(Web, Token));
    }
}
