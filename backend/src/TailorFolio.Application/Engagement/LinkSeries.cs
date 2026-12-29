namespace TailorFolio.Application.Engagement;

public readonly record struct LinkOccurrence(Guid Distribution, Guid Occurrence);
public enum PriorLinkHistory { Complete, HasEarlierFirst, Incomplete }
public enum LinkClickLabel { First, Repeat, FirstObserved }

public sealed record LinkObservation(LinkOccurrence Link, Guid Intent, DateTimeOffset ObservedAt, EngagementClass Classification);
public sealed record CountedLinkRequest(LinkObservation Observation, LinkClickLabel? ClickLabel);
public sealed record LinkCounts(int Requests, int First, int Repeat, int FirstObserved, int Automated, int Unknown);

public static class LinkSeries
{
    /// <summary>Recomputes occurrence labels from covered history, then applies an inclusive-start, exclusive-end window.</summary>
    public static IReadOnlyList<CountedLinkRequest> Recompute(IEnumerable<LinkObservation> history,
        DateTimeOffset start, DateTimeOffset end, IReadOnlyDictionary<LinkOccurrence, PriorLinkHistory>? priorHistory = null)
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
            var prior = priorHistory?.GetValueOrDefault(occurrence.Key, PriorLinkHistory.Incomplete) ?? PriorLinkHistory.Incomplete;
            var first = prior switch
            {
                PriorLinkHistory.Complete => LinkClickLabel.First,
                PriorLinkHistory.HasEarlierFirst => LinkClickLabel.Repeat,
                _ => LinkClickLabel.FirstObserved
            };
            foreach (var item in occurrence.OrderBy(item => item.ObservedAt).ThenBy(item => item.Intent))
            {
                if (item.ObservedAt >= end) break;
                if (item.Classification == EngagementClass.Excluded) continue;
                LinkClickLabel? label = null;
                if (item.Classification == EngagementClass.LikelyHuman)
                {
                    label = first;
                    first = LinkClickLabel.Repeat;
                }
                if (item.ObservedAt >= start) result.Add(new(item, label));
            }
        }
        return result;
    }

    public static LinkCounts Count(IReadOnlyCollection<CountedLinkRequest> requests) => new(requests.Count,
        requests.Count(item => item.ClickLabel == LinkClickLabel.First),
        requests.Count(item => item.ClickLabel == LinkClickLabel.Repeat),
        requests.Count(item => item.ClickLabel == LinkClickLabel.FirstObserved),
        requests.Count(item => item.Observation.Classification == EngagementClass.SuspectedAutomation),
        requests.Count(item => item.Observation.Classification == EngagementClass.Unknown));
}
