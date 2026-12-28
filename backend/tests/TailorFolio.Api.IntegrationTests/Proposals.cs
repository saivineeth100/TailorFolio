using Microsoft.Extensions.DependencyInjection;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Profiles;
using TailorFolio.Application.Proposals;
using TailorFolio.Domain.Matching;
using TailorFolio.Domain.Profiles;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class Proposals(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private const string Source = "Built deployment tooling and mentored developers.";
    private static readonly RewriteIntent Intent = new("deployment tooling", "concise", 5, "en");

    [Theory]
    [InlineData("revoke", GenerationStatus.Unavailable)]
    [InlineData("lock", GenerationStatus.ReviewRequired)]
    [InlineData("source", GenerationStatus.ReviewRequired)]
    [InlineData("job", GenerationStatus.ReviewRequired)]
    [InlineData("fork-preferences", GenerationStatus.ReviewRequired)]
    [InlineData("manual-only", GenerationStatus.Unavailable)]
    public async Task GenerationUsesExactConsentAndDiscardsResultsAfterConcurrentChanges(string change, GenerationStatus status)
    {
        using var client = Accounts.Client(host);
        var owner = await new Operations(host).Register(client);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var jobs = services.GetRequiredService<IMatchingContext>();
        var profiles = services.GetRequiredService<IProfiles>();
        var drafts = services.GetRequiredService<IDrafts>();
        var grants = services.GetRequiredService<IGrants>();
        var fields = services.GetRequiredService<IProposalFields>();
        var job = new Job(Guid.NewGuid(), "Proposal", "Engineer", new(2026, 12, 19), null, null, []);
        Assert.Equal(1, (await jobs.SaveJobAsync(owner, new(Guid.NewGuid(), 0, job), Token)).Version);
        var record = Guid.NewGuid();
        var otherRecord = Guid.NewGuid();
        ProfileEdit Profile(Guid id, int version, string text, bool manualOnly = false) =>
            new(Guid.NewGuid(), id, version, RecordKind.Project,
                [new("overview", text, Visibility.Eligible)], ManualOnly: manualOnly);
        Assert.NotNull((await profiles.SaveAsync(owner, Profile(record, 0, Source), Token)).Saved);
        Assert.NotNull((await profiles.SaveAsync(owner, Profile(otherRecord, 0, "Unapproved field."), Token)).Saved);
        var created = await drafts.CreateAsync(owner, new(Guid.NewGuid(), "Proposal", job.Id,
            [new(record, 1, ["overview"]), new(otherRecord, 1, ["overview"])], []), Token);
        var draft = Assert.IsType<DraftReference>(created.Saved);
        var snapshot = Assert.IsType<DraftSnapshot>(await drafts.ReadAsync(owner, draft.Id, Token));
        var target = Assert.Single(snapshot.Fields, field => field.Text == Source).Target;
        var otherTarget = Assert.Single(snapshot.Fields, field => field.Target != target).Target;
        var item = Guid.Parse(target.Item.Value);

        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        var permission = new Permission("tailor_resume", draft.Id, ProposalTarget.ConsentField(item, target.Key.Value),
            Application: job.Id);
        var grant = Assert.IsType<Grant>(await grants.ApproveAsync(owner, new(Guid.NewGuid(), "proposal-client",
            expires, [permission]), Token));
        var delegatedOwner = owner with { Client = "proposal-client" };
        var delegation = new Delegation(delegatedOwner, grant.Id, grant.Version, expires, ["proposals.create"]);
        var caller = new ProposalCaller(delegatedOwner, delegation);

        var baseline = new Fixture(_ => Task.CompletedTask);
        var generate = new GenerateProposal(fields, baseline, baseline);
        Assert.Equal(GenerationStatus.Unavailable, (await generate.RunAsync(caller, otherTarget, Intent, Token)).Status);
        Assert.Equal(0, baseline.Calls);
        Assert.Equal(GenerationStatus.Review, (await generate.RunAsync(caller, target, Intent, Token)).Status);
        Assert.Equal(GenerationStatus.Review, (await generate.RunAsync(new(owner), target, Intent, Token)).Status);

        var fixture = new Fixture(async token =>
        {
            using var next = host.Services.CreateScope();
            var writer = next.ServiceProvider;
            switch (change)
            {
                case "revoke":
                    Assert.True(await writer.GetRequiredService<IGrants>().RevokeAsync(owner, grant.Id, token));
                    break;
                case "lock":
                    Assert.NotNull((await writer.GetRequiredService<IDrafts>().EditAsync(owner, draft.Id,
                        new(Guid.NewGuid(), draft.Version, [new("lock", item, target.Key.Value)]), token)).Saved);
                    break;
                case "source":
                case "manual-only":
                    Assert.NotNull((await writer.GetRequiredService<IProfiles>().SaveAsync(owner,
                        Profile(record, 1, "Corrected master wording.", manualOnly: change == "manual-only"), token)).Saved);
                    break;
                case "job":
                    Assert.Equal(2, (await writer.GetRequiredService<IMatchingContext>().SaveJobAsync(owner,
                        new(Guid.NewGuid(), 1, job with { ExcludedRecords = [record] }), token)).Version);
                    break;
                case "fork-preferences":
                    Assert.NotNull((await writer.GetRequiredService<IDrafts>().EditAsync(owner, draft.Id,
                        new(Guid.NewGuid(), draft.Version, [], new([], [], [record])), token)).Saved);
                    break;
            }
        });
        var late = new GenerateProposal(fields, fixture, fixture);
        Assert.Equal(new GenerationResult(status), await late.RunAsync(caller, target, Intent, Token));
        Assert.Equal(1, fixture.Calls);
        Assert.Equal(new GenerationResult(status), await late.RunAsync(caller, target, Intent, Token));
        Assert.Equal(1, fixture.Calls);
        var saved = Assert.IsType<DraftSnapshot>(await drafts.ReadAsync(owner, draft.Id, Token));
        Assert.All(saved.Fields, field => Assert.Null(field.Replacement));
    }

    private sealed class Fixture(Func<CancellationToken, Task> onDispatch) : IFieldRewriter, IRewriteEvidence
    {
        public int Calls { get; private set; }

        public async Task<RewriteResponse> RewriteAsync(RewriteRequest request, CancellationToken token)
        {
            Calls++;
            Assert.Equal(new RewriteSource("overview", 1, Source), request.Source);
            await onDispatch(token);
            return new(request.Target, RewriteOutcome.Proposed, "Built deployment tooling.", "Matches the requested focus.");
        }

        public bool Supports(RewriteSource source, RewriteResponse candidate) =>
            source.Text == Source && candidate.Text == "Built deployment tooling." &&
            candidate.Reason == "Matches the requested focus.";
    }
}
