using TailorFolio.Application.Matching;

namespace TailorFolio.Application.UnitTests.Matching;

public sealed class RequirementTests
{
    private static readonly Revision<Job> Job = new(2,
        new(Guid.NewGuid(), "Private", "Engineer", new(2026, 12, 19), null, "SQL required.", []));

    [Fact]
    public async Task ManualCriteriaBypassParsingAndCannotAssertEvidence()
    {
        var service = new InterpretRequirements(new UnexpectedParser());
        var token = TestContext.Current.CancellationToken;
        var result = await service.InterpretAsync(Job, [new(" SQL ", Priority.Preferred, RequirementSetting.Work)], token);
        var criterion = Assert.Single(result!.Criteria);
        Assert.Equal("SQL", criterion.Topic);
        Assert.False(criterion.HardCondition);
        Assert.Equal(EvidenceStatus.Unassessed, criterion.Evidence);
        Assert.Null(await service.InterpretAsync(Job, [new(" ", Priority.Required, RequirementSetting.Work)], token));
        Assert.Null(await service.InterpretAsync(Job, [new("SQL", (Priority)99, RequirementSetting.Work)], token));
        Assert.Null(await service.InterpretAsync(Job, [], token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.InterpretAsync(Job, null, new CancellationToken(true)));
    }

    [Fact]
    public async Task RejectsEntireMalformedProviderBatch()
    {
        var service = new InterpretRequirements(new InvalidParser());
        Assert.Null(await service.InterpretAsync(Job, null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AmbiguityAndEvidenceAreIndependentOfPriority()
    {
        var service = new InterpretRequirements(new LocalJobParser());
        var job = Job with { Value = Job.Value with { Description = "SQL required and mentoring preferred. Go is not required." } };
        var review = await service.InterpretAsync(job, null, TestContext.Current.CancellationToken);
        var criteria = review!.Criteria;
        Assert.True(criteria[0].HardCondition);
        Assert.False(criteria[1].HardCondition);
        Assert.True(criteria[2].NeedsReview);
        Assert.False(criteria[2].HardCondition);
        Assert.Equal(EvidenceStatus.Missing, criteria[0].Assess([]).Evidence);
        Assert.True(criteria[0].Assess([EvidenceStatus.Related]).Uncovered);
        Assert.False(criteria[0].Assess([EvidenceStatus.Related, EvidenceStatus.Supported]).Uncovered);
        Assert.Null(criteria[0].Uncovered);
    }

    private sealed class InvalidParser : IJobParser
    {
        public Task<Proposal[]> ParseAsync(string description, CancellationToken token) =>
            Task.FromResult<Proposal[]>([new(new("SQL", Priority.Required, RequirementSetting.Work), false),
                new(new("Invalid", Priority.Required, (RequirementSetting)99), false)]);
    }

    private sealed class UnexpectedParser : IJobParser
    {
        public Task<Proposal[]> ParseAsync(string description, CancellationToken token) =>
            throw new InvalidOperationException("Manual criteria must not send the job to a provider.");
    }
}
