using TailorFolio.Application.Matching;
using TailorFolio.Domain.Matching;
using TailorFolio.Domain.Profiles;

namespace TailorFolio.Application.UnitTests.Matching;

public sealed class RankingTests
{
    private static readonly DateOnly Today = new(2026, 12, 19);

    private static SearchRecord Record(RecordKind kind, string key, string text) =>
        new(Guid.NewGuid(), kind, EvidenceSetting.Unknown, new() { [key] = text });

    private static Assessment Search(string topic, RequirementSetting setting, SearchRecord[] records,
        Vocabulary? vocabulary = null, SearchFilters? filters = null) =>
        Assert.Single(Ranking.Evaluate(new(Guid.NewGuid(), 3, Today, [new(1, topic, Priority.Required, setting, false)]),
            records, vocabulary ?? Vocabulary.Empty, filters ?? new(), TestContext.Current.CancellationToken));

    [Fact]
    public void DeploymentCoordinationAndCourseworkRemainDistinct()
    {
        var project = Record(RecordKind.Project, "overview", "Built an internal dashboard that showed deployment status to two teams.");
        var achievement = Record(RecordKind.Achievement, "text", "Coordinated a release across two teams.") with
        { Setting = EvidenceSetting.PaidWork };
        var course = Record(RecordKind.Course, "description", "Coursework covered monitoring and access management.");
        course.Fields.Add("title", "Cloud Foundations");
        SearchRecord[] records = [project, achievement, achievement, course];
        var vocabulary = new Vocabulary([new(Guid.NewGuid(), "deployment tooling", ["dashboard that showed deployment status"]),
            new(Guid.NewGuid(), "cross-team collaboration", ["Coordinated a release across two teams"])], []);
        var tools = Search("deployment tooling", RequirementSetting.HandsOn, records, vocabulary);
        Assert.Equal(project.Id, Assert.Single(tools.Matches).Record);
        Assert.False(tools.Criterion.Uncovered);
        var teams = Search("cross-team collaboration", RequirementSetting.Work, records, vocabulary);
        Assert.Equal(achievement.Id, Assert.Single(teams.Matches).Record);
        Assert.False(teams.Criterion.Uncovered);
        var access = Search("access management", RequirementSetting.HandsOn, records);
        Assert.Equal(EvidenceStatus.Related, Assert.Single(access.Matches).Status);
        Assert.True(access.Criterion.Uncovered);
        Assert.False(Search("cloud", RequirementSetting.Coursework, records).Criterion.Uncovered);
        Assert.Empty(Search("automated deployments", RequirementSetting.HandsOn, records).Matches);
        Assert.Empty(Search("manager", RequirementSetting.Work,
            [Record(RecordKind.Achievement, "text", "Mentored three junior developers.")]).Matches);
    }

    [Fact]
    public void ApprovedAliasesRetrieveUntaggedDescriptionsButOnlyAssociationsPassStrictFilters()
    {
        var term = new Term(Guid.NewGuid(), "PostgreSQL", ["Postgres"]);
        var other = Guid.NewGuid();
        var untagged = Record(RecordKind.Project, "overview", "Tuned PostgreSQL queries.");
        var tagged = Record(RecordKind.Project, "overview", "Built a dashboard.");
        var vocabulary = new Vocabulary([term, new(other, "Cloud", [])], [new(tagged.Id, term.Id, Approval.Confirmed)]);
        Assessment Run(SearchFilters filters) => Search("Postgres", RequirementSetting.HandsOn, [tagged, untagged], vocabulary, filters);
        var preferred = Run(new(Any: [term.Id]));
        Assert.Equal(untagged.Id, preferred.Matches[0].Record);
        Assert.Contains("alias", preferred.Matches[0].Reason);
        Assert.Equal(EvidenceStatus.Related, preferred.Matches[1].Status);
        Assert.Equal(tagged.Id, Assert.Single(Run(new(Strict: true, All: [term.Id], Any: [])).Matches).Record);
        Assert.Empty(Run(new(Strict: true, Any: [other])).Matches);
        Assert.Single(Run(new(Excluded: [term.Id])).Matches);
        Assert.Empty(Run(new(Strict: true, All: [term.Id], Excluded: [term.Id])).Matches);
    }

    [Fact]
    public void PreferredTagsBreakTiesAndPartialDatesStraddlingTheWindowNeedReview()
    {
        var first = Record(RecordKind.Project, "overview", "Tuned queries");
        var second = Record(RecordKind.Project, "overview", "Tuned queries");
        var third = Record(RecordKind.Project, "overview", "Tuned queries");
        first.Fields.Add("end", "2026-01");
        second.Fields.Add("end", "2025");
        third.Fields.Add("end", "2024");
        var term = new Term(Guid.NewGuid(), "Database", []);
        var vocabulary = new Vocabulary([term], [new(second.Id, term.Id, Approval.Entered)]);
        var result = Search("queries", RequirementSetting.HandsOn, [first, second, third], vocabulary,
            new(Any: [term.Id], LastYears: 2));
        Assert.Equal([second.Id, first.Id, third.Id], result.Matches.Select(m => m.Record));
        Assert.Equal(EvidenceStatus.NeedsConfirmation, result.Matches[2].Status);
    }

    [Fact]
    public void StrongerAliasBeatsTerminologyButDirectEvidenceWinsTies()
    {
        var project = Record(RecordKind.Project, "overview", "Tuned Postgres queries");
        project.Fields.Add("technologies", "PostgreSQL");
        var vocabulary = new Vocabulary([new(Guid.NewGuid(), "PostgreSQL", ["Postgres"])], []);
        Match Run() => Assert.Single(Search("PostgreSQL", RequirementSetting.HandsOn, [project], vocabulary).Matches);
        var match = Run();
        Assert.Equal(EvidenceStatus.Supported, match.Status);
        Assert.Equal("overview", match.Field);
        Assert.Contains("alias", match.Reason);
        project.Fields.Add("approach", "Tuned Postgres queries");
        project.Fields.Add("outcome", "Tuned PostgreSQL queries");
        Assert.Equal("outcome", Run().Field);
    }

    [Theory]
    [InlineData("2024-12-25", "2024", EvidenceStatus.Supported)]
    [InlineData("2024-12-19", "2024", EvidenceStatus.Supported)]
    [InlineData("2024-12-18", "2024", EvidenceStatus.NeedsConfirmation)]
    [InlineData("2024", "2024", EvidenceStatus.NeedsConfirmation)]
    [InlineData("2023", "2025", EvidenceStatus.Supported)]
    public void IntervalUsesBothEndpoints(string start, string end, EvidenceStatus expected)
    {
        var project = Record(RecordKind.Project, "overview", "Tuned queries");
        project.Fields.Add("start", start);
        project.Fields.Add("end", end);
        var result = Search("queries", RequirementSetting.HandsOn, [project], filters: new(LastYears: 2));
        Assert.Equal(expected, Assert.Single(result.Matches).Status);
    }

    [Theory]
    [InlineData("2026-12-19", false, CredentialState.Current, EvidenceStatus.Supported)]
    [InlineData("2026", false, CredentialState.Uncertain, EvidenceStatus.NeedsConfirmation)]
    [InlineData("2025", false, CredentialState.Expired, EvidenceStatus.Related)]
    [InlineData(null, true, CredentialState.NonExpiring, EvidenceStatus.Supported)]
    [InlineData(null, false, CredentialState.Unknown, EvidenceStatus.NeedsConfirmation)]
    public void CurrentCredentialsRespectPrecision(string? expiry, bool permanent, CredentialState validity, EvidenceStatus status)
    {
        var record = Record(RecordKind.Certification, "credential", "Cloud");
        record.Fields.Add("issued", "2024");
        if (expiry != null) record.Fields.Add("expiry", expiry);
        if (permanent) record.Fields.Add("nonExpiring", "true");
        var match = Assert.Single(Search("Cloud", RequirementSetting.CurrentCredential, [record]).Matches);
        Assert.Equal(validity, match.Validity);
        Assert.Equal(status, match.Status);
    }
}
