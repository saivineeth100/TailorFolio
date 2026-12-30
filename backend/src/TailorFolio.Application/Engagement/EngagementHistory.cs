namespace TailorFolio.Application.Engagement;

public enum PriorActivityHistory { Complete, HasEarlierFirst, Incomplete }
public enum ActivityOrder { First, Repeat, FirstObserved }

internal static class EngagementHistory
{
    internal static ActivityOrder FirstOrder(PriorActivityHistory prior) => prior switch
    {
        PriorActivityHistory.Complete => ActivityOrder.First,
        PriorActivityHistory.HasEarlierFirst => ActivityOrder.Repeat,
        _ => ActivityOrder.FirstObserved
    };
}
