namespace TailorFolio.Application.Engagement;

public sealed record WebNavigationObservation(Guid Distribution, Guid Navigation, Guid? Session, DateTimeOffset RequestedAt,
    DateTimeOffset? PixelAt, DateTimeOffset? VisibleAt, EngagementClass Classification);

public sealed record PdfViewerObservation(Guid Distribution, Guid Session, DateTimeOffset ObservedAt);
public sealed record PdfPageObservation(Guid Distribution, Guid Session, int Page, DateTimeOffset ObservedAt);
public sealed record PdfDownloadObservation(Guid Distribution, Guid Intent, DateTimeOffset ObservedAt);

public sealed record WebActivityCounts(int PageRequests, int PixelRequests, int VisibleNavigations,
    int FirstViews, int RepeatViews, int FirstObservedViews);

public sealed record HostedPdfActivityCounts(int ViewerSessions, int PagesShown, int ExplicitDownloads)
{
    public int? OfflineOpens => null;
}

/// <summary>Counts retained, pre-authorized observations within an inclusive-start, exclusive-end window.</summary>
public static class ActivitySeries
{
    /// <summary>Uses the earliest qualified visibility in each session and accounts for earlier covered history before filtering.</summary>
    public static WebActivityCounts CountWeb(IEnumerable<WebNavigationObservation> history,
        DateTimeOffset start, DateTimeOffset end, IReadOnlyDictionary<Guid, PriorActivityHistory>? priorHistory = null)
    {
        if (start >= end) throw new ArgumentOutOfRangeException(nameof(end));

        var navigations = history.GroupBy(item => (item.Distribution, item.Navigation)).Select(replays =>
        {
            var navigation = replays.First();
            if (replays.Any(other => other != navigation))
                throw new ArgumentException("Conflicting observations share a web navigation identity.", nameof(history));
            return navigation;
        }).Where(item => item.Classification != EngagementClass.Excluded).ToArray();

        var sessions = navigations.Where(item => item.Classification == EngagementClass.LikelyHuman &&
                item.Session.HasValue && item.VisibleAt.HasValue)
            .GroupBy(item => (item.Distribution, item.Session))
            .Select(session => (session.Key.Distribution, session.Key.Session, VisibleAt: session.Min(item => item.VisibleAt)))
            .GroupBy(session => session.Distribution);

        var firstCount = 0;
        var repeatCount = 0;
        var firstObservedCount = 0;
        foreach (var distribution in sessions)
        {
            var prior = priorHistory?.GetValueOrDefault(distribution.Key, PriorActivityHistory.Incomplete) ??
                PriorActivityHistory.Incomplete;
            var order = EngagementHistory.FirstOrder(prior);
            foreach (var session in distribution.OrderBy(item => item.VisibleAt).ThenBy(item => item.Session))
            {
                if (session.VisibleAt >= end) break;
                if (session.VisibleAt >= start)
                {
                    switch (order)
                    {
                        case ActivityOrder.First:
                            firstCount++;
                            break;
                        case ActivityOrder.Repeat:
                            repeatCount++;
                            break;
                        case ActivityOrder.FirstObserved:
                            firstObservedCount++;
                            break;
                    }
                }
                order = ActivityOrder.Repeat;
            }
        }

        return new(navigations.Count(item => InWindow(item.RequestedAt, start, end)),
            navigations.Count(item => InWindow(item.PixelAt, start, end)),
            navigations.Count(item => InWindow(item.VisibleAt, start, end)), firstCount, repeatCount, firstObservedCount);
    }

    public static HostedPdfActivityCounts CountHostedPdf(IEnumerable<PdfViewerObservation> viewers,
        IEnumerable<PdfPageObservation> pages, IEnumerable<PdfDownloadObservation> downloads, DateTimeOffset start, DateTimeOffset end)
    {
        if (start >= end) throw new ArgumentOutOfRangeException(nameof(end));

        return new(
            viewers.GroupBy(item => (item.Distribution, item.Session))
                .Count(session => InWindow(session.Min(item => item.ObservedAt), start, end)),
            pages.GroupBy(item => (item.Distribution, item.Session, item.Page))
                .Count(page => InWindow(page.Min(item => item.ObservedAt), start, end)),
            downloads.GroupBy(item => (item.Distribution, item.Intent))
                .Count(intent => InWindow(intent.Min(item => item.ObservedAt), start, end)));
    }

    private static bool InWindow(DateTimeOffset? time, DateTimeOffset start, DateTimeOffset end) =>
        time >= start && time < end;
}
