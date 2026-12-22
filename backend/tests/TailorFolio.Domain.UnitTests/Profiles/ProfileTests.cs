using TailorFolio.Domain.Profiles;

namespace TailorFolio.Domain.UnitTests.Profiles;

public sealed class ProfileTests
{
    [Fact]
    public void InvalidFieldsCannotBypassRecordRules()
    {
        Assert.False(ProfileRules.Valid(RecordKind.Project, [new("notes", "note", Visibility.Eligible)]));
        Assert.False(ProfileRules.Valid(RecordKind.Project, [new("evidence", "link", Visibility.Hidden)]));
        Assert.False(ProfileRules.Valid(RecordKind.Employment, [new("title", "one"), new("title", "two")]));
        Assert.False(ProfileRules.Valid(RecordKind.Employment, [new("employer", "name", Descriptive: true)]));
        Assert.False(ProfileRules.Valid(RecordKind.Project, [new("custom.key", "unlabeled")]));
        Assert.False(ProfileRules.Valid(RecordKind.Education, [new("employer", "company")]));
        Assert.False(ProfileRules.Valid(RecordKind.Employment, [new("ongoing", "true"), new("end", "2025")]));
        Assert.False(ProfileRules.Valid(RecordKind.License, [new("nonExpiring", "true"), new("expiry", "2025")]));
        Assert.True(ProfileRules.Valid(RecordKind.License, [new("nonExpiring", "true")]));
        Assert.True(ProfileRules.Valid(RecordKind.Employment, [new("ongoing", "true")]));
        Assert.False(ProfileRules.AllowsParent(RecordKind.Achievement, RecordKind.Achievement));
    }

    [Theory]
    [InlineData("2024", "2024-01", true)]
    [InlineData("2024-02-29", "2024", true)]
    [InlineData("2023-02-29", "2024", false)]
    [InlineData("2025", "2024-12", false)]
    [InlineData("2024-07", "2024-06-30", false)]
    [InlineData("2024-00", "2025", false)]
    public void CompareOnlyKnownPrecision(string start, string end, bool valid)
    {
        Assert.Equal(valid, ProfileRules.Valid(RecordKind.Employment, [
            new("start", start), new("end", end)]));
    }
}
