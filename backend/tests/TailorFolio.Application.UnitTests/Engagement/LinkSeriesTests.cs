using TailorFolio.Application.Engagement;

namespace TailorFolio.Application.UnitTests.Engagement;

public sealed class LinkSeriesTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
    private static readonly LinkOccurrence Demo = new(Guid.NewGuid(), Guid.NewGuid());
    private static readonly LinkOccurrence Repository = new(Demo.Distribution, Guid.NewGuid());
    private static readonly LinkOccurrence SecondCopy = new(Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void SplitsWebAndPdfRequestsAfterDeduplication()
    {
        var web = Observation(Demo, 1);
        var pdf = Observation(Demo, 2) with { FromPdf = true };
        var counted = LinkSeries.Count(LinkSeries.Recompute([web, pdf, pdf], Start, Start.AddMinutes(3)));
        Assert.Equal(2, counted.Requests);
        Assert.Equal(1, counted.WebRequests);
        Assert.Equal(1, counted.PdfRequests);
    }

    [Fact]
    public void ReplaysSixRequestsAndRevisesFirstAcrossWindow()
    {
        var e1 = Observation(Demo, 1, EngagementClass.SuspectedAutomation);
        var e2 = Observation(Demo, 2, EngagementClass.Unknown);
        var e3 = Observation(Demo, 3);
        var e4 = Observation(Demo, 4);
        var e5 = Observation(Demo, 5, EngagementClass.SuspectedAutomation);
        var e6 = Observation(Demo, 6);
        LinkObservation[] history = [e1, e2, e4, e5, e6, e3, e3];
        var complete = Complete(Demo);
        var end = Start.AddMinutes(7);

        var before = LinkSeries.Recompute(history, Start, end, complete);
        Assert.Equal(e3, Assert.Single(before, item => item.ClickLabel == ActivityOrder.First).Observation);
        Assert.Equal(new LinkCounts(6, 1, 2, 0, 2, 1), LinkSeries.Count(before));
        Assert.Equal(new LinkCounts(3, 0, 2, 0, 1, 0),
            LinkSeries.Count(LinkSeries.Recompute(history, e4.ObservedAt, end, complete)));

        var revised = history.Select(item => item.Intent == e3.Intent
            ? item with { Classification = EngagementClass.SuspectedAutomation }
            : item);
        Assert.Equal(new LinkCounts(6, 1, 1, 0, 3, 1),
            LinkSeries.Count(LinkSeries.Recompute(revised, Start, end, complete)));
        var revisedWindow = LinkSeries.Recompute(revised, e4.ObservedAt, end, complete);
        Assert.Equal(e4, Assert.Single(revisedWindow, item => item.ClickLabel == ActivityOrder.First).Observation);
        Assert.Equal(new LinkCounts(3, 1, 1, 0, 1, 0), LinkSeries.Count(revisedWindow));
    }

    [Fact]
    public void IsolatesTwoLinkOccurrencesAndSecondCopy()
    {
        var c1 = Observation(Demo, 1);
        var c2 = Observation(Repository, 2);
        var c3 = Observation(Demo, 3);
        var c4 = Observation(SecondCopy, 4) with { Intent = c3.Intent };
        var end = Start.AddMinutes(5);
        var complete = Complete(Demo, Repository, SecondCopy);
        var counts = LinkSeries.Recompute([c1, c2, c3, c3, c4], Start, end, complete);
        Assert.Equal(new LinkCounts(3, 2, 1, 0, 0, 0), LinkSeries.Count(
            counts.Where(item => item.Observation.Link.Distribution == Demo.Distribution).ToArray()));
        Assert.Equal(new LinkCounts(1, 1, 0, 0, 0, 0), LinkSeries.Count(
            counts.Where(item => item.Observation.Link == SecondCopy).ToArray()));

        var reclassified = LinkSeries.Recompute([c1 with { Classification = EngagementClass.SuspectedAutomation }, c2, c3, c4],
            Start, end, complete);
        Assert.Equal(c3, Assert.Single(reclassified, item => item.Observation.Link == Demo &&
            item.ClickLabel == ActivityOrder.First).Observation);
    }

    [Fact]
    public void HandlesPriorHistoryTieBreakingAndExclusiveEnd()
    {
        var first = Observation(Demo, 1) with { Intent = new Guid(1, 0, 0, new byte[8]) };
        var second = first with { Intent = new Guid(2, 0, 0, new byte[8]) };
        var end = Start.AddMinutes(2);
        var excluded = Observation(Demo, 0, EngagementClass.Excluded);
        var afterWindow = Observation(Demo, 2);
        var observed = LinkSeries.Recompute([second, afterWindow, excluded, first], Start, end);
        Assert.Equal(first, Assert.Single(observed, item => item.ClickLabel == ActivityOrder.FirstObserved).Observation);
        Assert.Equal(new LinkCounts(2, 0, 1, 1, 0, 0), LinkSeries.Count(observed));

        var history = new Dictionary<LinkOccurrence, PriorActivityHistory> { [Demo] = PriorActivityHistory.HasEarlierFirst };
        Assert.Equal(ActivityOrder.Repeat,
            Assert.Single(LinkSeries.Recompute([first], Start, end, history)).ClickLabel);
        Assert.Throws<ArgumentException>(() => LinkSeries.Recompute([first, first with { ObservedAt = Start }], Start, end));
    }

    private static LinkObservation Observation(LinkOccurrence link, int minute, EngagementClass classification = EngagementClass.LikelyHuman) =>
        new(link, Guid.NewGuid(), Start.AddMinutes(minute), classification);

    private static Dictionary<LinkOccurrence, PriorActivityHistory> Complete(params LinkOccurrence[] links) =>
        links.ToDictionary(link => link, _ => PriorActivityHistory.Complete);
}
