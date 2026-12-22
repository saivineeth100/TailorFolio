using TailorFolio.Domain.Matching;

namespace TailorFolio.Domain.UnitTests.Matching;

public sealed class VocabularyTests
{
    [Fact]
    public void AliasCollisionFailsAndPreviewCountsEachChangedRecordOnce()
    {
        var first = new Term(Guid.NewGuid(), "PostgreSQL", ["Postgres"]);
        var other = new Term(Guid.NewGuid(), "Database", [" postgres "]);
        var id = Guid.NewGuid();
        var before = new Vocabulary([first], [new(id, first.Id, Approval.Entered)]);
        Assert.True(before.Valid());
        Assert.False((before with { Terms = [first, other] }).Valid());
        Assert.False((before with { Tags = [new(id, first.Id, (Approval)9)] }).Valid());
        var after = new Vocabulary([other], [new(id, other.Id, Approval.Confirmed)]);
        Assert.Equal([id], before.Affected(after));
        Assert.Empty(before.Affected(before));
        Assert.Equal([id], before.Affected(before with { Terms = [first with { Aliases = ["PG"] }] }));
        Assert.Equal([id], before.Affected(Vocabulary.Empty));
    }
}
