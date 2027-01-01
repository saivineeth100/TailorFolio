namespace TailorFolio.Application.Engagement;

public readonly record struct LinkOccurrence(Guid Distribution, Guid Occurrence);

public sealed record LinkObservation(LinkOccurrence Link, Guid Intent, DateTimeOffset ObservedAt, EngagementClass Classification,
    bool FromPdf = false);
public sealed record CountedLinkRequest(LinkObservation Observation, ActivityOrder? ClickLabel);
public sealed record LinkCounts(int Requests, int First, int Repeat, int FirstObserved, int Automated, int Unknown,
    int PdfRequests = 0)
{
    public int WebRequests => Requests - PdfRequests;
}

public static class LinkSeries
{
    /// <summary>Recomputes occurrence labels from covered history, then applies an inclusive-start, exclusive-end window.</summary>
    public static IReadOnlyList<CountedLinkRequest> Recompute(IEnumerable<LinkObservation> history,
        DateTimeOffset start, DateTimeOffset end, IReadOnlyDictionary<LinkOccurrence, PriorActivityHistory>? priorHistory = null)
    {
        if (start >= end) throw new ArgumentOutOfRangeException(nameof(end));

        var distinct = history.GroupBy(item => (item.Link, item.Intent)).Select(replays =>
        {
            var observation = replays.First();
            if (replays.Any(other => other != observation))
                throw new ArgumentException("Conflicting observations share a link event identity.", nameof(history));
            return observation;
        });
        List<CountedLinkRequest> result = [];
        foreach (var occurrence in distinct.GroupBy(item => item.Link)
            .OrderBy(group => group.Key.Distribution).ThenBy(group => group.Key.Occurrence))
        {
            var prior = priorHistory?.GetValueOrDefault(occurrence.Key, PriorActivityHistory.Incomplete) ?? PriorActivityHistory.Incomplete;
            var first = EngagementHistory.FirstOrder(prior);
            foreach (var item in occurrence.OrderBy(item => item.ObservedAt).ThenBy(item => item.Intent))
            {
                if (item.ObservedAt >= end) break;
                if (item.Classification == EngagementClass.Excluded) continue;
                ActivityOrder? label = null;
                if (item.Classification == EngagementClass.LikelyHuman)
                {
                    label = first;
                    first = ActivityOrder.Repeat;
                }
                if (item.ObservedAt >= start) result.Add(new(item, label));
            }
        }
        return result;
    }

    public static LinkCounts Count(IReadOnlyCollection<CountedLinkRequest> requests) => new(requests.Count,
        requests.Count(item => item.ClickLabel == ActivityOrder.First),
        requests.Count(item => item.ClickLabel == ActivityOrder.Repeat),
        requests.Count(item => item.ClickLabel == ActivityOrder.FirstObserved),
        requests.Count(item => item.Observation.Classification == EngagementClass.SuspectedAutomation),
        requests.Count(item => item.Observation.Classification == EngagementClass.Unknown),
        requests.Count(item => item.Observation.FromPdf));
}
