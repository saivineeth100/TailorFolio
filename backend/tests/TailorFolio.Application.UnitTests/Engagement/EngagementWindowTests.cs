using TailorFolio.Application.Engagement;

namespace TailorFolio.Application.UnitTests.Engagement;

public sealed class EngagementWindowTests
{
    [Theory]
    [InlineData(3, 8, 23)]
    [InlineData(11, 1, 25)]
    public void ResolvesLocalDatesAcrossDaylightSavingTransitions(int month, int day, int hours)
    {
        var from = new DateOnly(2026, month, day);
        var window = Assert.IsType<EngagementWindow>(EngagementWindow.Resolve(from, from.AddDays(1), "America/Los_Angeles"));
        Assert.Equal(TimeSpan.FromHours(hours), window.End - window.Start);
        Assert.Equal(TimeSpan.Zero, window.Start.Offset);
        Assert.Equal(TimeSpan.Zero, window.End.Offset);
    }

    [Fact]
    public void RejectsInvalidWindowAndUnknownZone()
    {
        var from = new DateOnly(2026, 12, 19);
        Assert.Null(EngagementWindow.Resolve(from, from, "UTC"));
        Assert.Null(EngagementWindow.Resolve(from, from.AddDays(367), "UTC"));
        Assert.Null(EngagementWindow.Resolve(from, from.AddDays(1), "invalid-zone"));
    }
}
