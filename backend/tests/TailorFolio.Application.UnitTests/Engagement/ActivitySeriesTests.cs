using TailorFolio.Application.Engagement;

namespace TailorFolio.Application.UnitTests.Engagement;

public sealed class ActivitySeriesTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid WebCopy = Guid.NewGuid();
    private static readonly Guid PdfCopy = Guid.NewGuid();
    private static readonly Guid FirstSession = Guid.NewGuid();
    private static readonly Guid ReturnSession = Guid.NewGuid();

    [Fact]
    public void ReplaysNavigationAndHostedViewerFixture()
    {
        var first = Navigation(WebCopy, FirstSession, 0) with { PixelAt = Start.AddSeconds(1) };
        var reload = Navigation(WebCopy, FirstSession, 1);
        var returned = Navigation(WebCopy, ReturnSession, 2);
        var counts = ActivitySeries.CountWeb([first, reload, returned, first], Start, Start.AddMinutes(5),
            new Dictionary<Guid, PriorActivityHistory> { [WebCopy] = PriorActivityHistory.Complete });
        Assert.Equal(new WebActivityCounts(3, 1, 3, 1, 1, 0), counts);

        var viewer = new PdfViewerObservation(PdfCopy, FirstSession, Start);
        var firstPage = new PdfPageObservation(PdfCopy, FirstSession, 1, Start.AddSeconds(1));
        var secondPage = firstPage with { Page = 2, ObservedAt = Start.AddSeconds(2) };
        var download = new PdfDownloadObservation(PdfCopy, Guid.NewGuid(), Start.AddSeconds(4));
        // The two range reads in the fixture are delivery traffic outside the observation inputs.
        var hosted = ActivitySeries.CountHostedPdf([viewer],
            [firstPage, secondPage, firstPage with { ObservedAt = Start.AddSeconds(3) }],
            [download, download], Start, Start.AddMinutes(5));
        Assert.Equal(new HostedPdfActivityCounts(1, 2, 1), hosted);
        Assert.Null(hosted.OfflineOpens);
    }

    [Fact]
    public void AssignsWebSessionOrderBeforeWindowAndKeepsCopiesIndependent()
    {
        var otherCopy = Guid.NewGuid();
        var early = Navigation(WebCopy, FirstSession, 0);
        var reloaded = Navigation(WebCopy, FirstSession, 2);
        var returned = Navigation(WebCopy, ReturnSession, 2);
        var other = returned with { Distribution = otherCopy };
        var boundary = Navigation(WebCopy, Guid.NewGuid(), 4) with { VisibleAt = Start.AddMinutes(4) };
        var prior = new Dictionary<Guid, PriorActivityHistory>
        {
            [WebCopy] = PriorActivityHistory.Complete,
            [otherCopy] = PriorActivityHistory.Complete
        };

        var result = ActivitySeries.CountWeb([returned, reloaded, early, other, boundary],
            Start.AddMinutes(2), Start.AddMinutes(4), prior);
        Assert.Equal(new WebActivityCounts(3, 0, 3, 1, 1, 0), result);
        Assert.Throws<ArgumentException>(() => ActivitySeries.CountWeb(
            [early, early with { Session = ReturnSession }], Start, Start.AddMinutes(4)));
    }

    [Fact]
    public void DistinguishesRawNavigationEvidenceFromCountedViewsAndIncompleteHistory()
    {
        var noVisibility = Navigation(WebCopy, FirstSession, 0) with { VisibleAt = null, PixelAt = Start };
        var unknown = Navigation(WebCopy, FirstSession, 1) with { Classification = EngagementClass.Unknown };
        var noSession = Navigation(WebCopy, null, 2);
        var excluded = Navigation(WebCopy, FirstSession, 3) with { Classification = EngagementClass.Excluded };
        var admitted = Navigation(WebCopy, ReturnSession, 4);
        WebNavigationObservation[] navigations = [noVisibility, unknown, noSession, excluded, admitted];
        var end = Start.AddMinutes(5);

        Assert.Equal(new WebActivityCounts(4, 1, 3, 0, 0, 1), ActivitySeries.CountWeb(navigations, Start, end));
        var prior = new Dictionary<Guid, PriorActivityHistory> { [WebCopy] = PriorActivityHistory.HasEarlierFirst };
        Assert.Equal(new WebActivityCounts(4, 1, 3, 0, 1, 0), ActivitySeries.CountWeb(navigations, Start, end, prior));
    }

    [Fact]
    public void CountsPdfPagesAndDownloadsByTheirOwnOccurrenceTimes()
    {
        var secondCopy = Guid.NewGuid();
        var windowStart = Start.AddMinutes(1);
        var windowEnd = Start.AddMinutes(2);
        var viewer = new PdfViewerObservation(PdfCopy, FirstSession, Start);
        var earlyPage = new PdfPageObservation(PdfCopy, FirstSession, 1, Start);
        var returnPage = earlyPage with { ObservedAt = windowStart };
        var anotherSession = returnPage with { Session = ReturnSession };
        var secondPage = returnPage with { Page = 2 };
        var earlyDownload = new PdfDownloadObservation(PdfCopy, Guid.NewGuid(), Start);
        var repeatedDownload = earlyDownload with { ObservedAt = windowStart };

        var result = ActivitySeries.CountHostedPdf(
            [viewer, viewer with { Session = ReturnSession, ObservedAt = windowStart }],
            [earlyPage, returnPage, anotherSession, secondPage, secondPage with { ObservedAt = windowEnd }],
            [earlyDownload, repeatedDownload, repeatedDownload with { Distribution = secondCopy },
                repeatedDownload with { Intent = Guid.NewGuid(), ObservedAt = windowEnd }],
            windowStart, windowEnd);
        Assert.Equal(new HostedPdfActivityCounts(1, 2, 1), result);
    }

    private static WebNavigationObservation Navigation(Guid distribution, Guid? session, int minute)
    {
        var requested = Start.AddMinutes(minute);
        return new(distribution, Guid.NewGuid(), session, requested, null, requested.AddSeconds(2), EngagementClass.LikelyHuman);
    }
}
