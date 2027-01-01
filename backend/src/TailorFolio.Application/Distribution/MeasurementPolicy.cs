namespace TailorFolio.Application.Distribution;

[Flags]
public enum MeasurementSignals
{
    None = 0,
    WebActivity = 1,
    ViewerActivity = 2,
    DownloadRequests = 4,
    LinkRequests = 8,
    PdfLinkRequests = 16,
    All = WebActivity | ViewerActivity | DownloadRequests | LinkRequests | PdfLinkRequests
}

public enum MeasurementSurface { Web, HostedPdf, DownloadedPdf }

public enum MeasurementStatus { Off, PolicyUnavailable, Disabled, Inactive, Requested }

public sealed record MeasurementState(MeasurementSignals Requested, int? PolicyVersion, int CollectionVersion,
    MeasurementStatus Status, DateTimeOffset? DisabledAt, bool Automatic = false);

/// <summary>Approved deployment configuration. Unset or incomplete policy suppresses measurement.</summary>
public sealed record MeasurementPolicy(int Version, int DetailDays, int AggregateDays, bool RetentionAvailable,
    bool WebPixelEnabled = false, int AutomaticPolicyVersion = 0)
{
    public bool Available => Version > 0 && RetentionAvailable &&
        DetailDays is > 0 and <= 365 && AggregateDays >= DetailDays && AggregateDays <= 365;

    // Automatic collection is scoped to a particular policy and does not use the optional pixel.
    public bool Automatic => Available && AutomaticPolicyVersion == Version;
    public bool PixelAvailable => Available && !Automatic && WebPixelEnabled;
}

/// <summary>Server-verified recipient choice and signal. Only trusted delivery code may construct this context.</summary>
public sealed record MeasurementContext(Guid Distribution, Guid Revision, int PolicyVersion, int CollectionVersion,
    MeasurementSurface Surface, MeasurementSignals Signal, bool NoticeSatisfied, bool ChoiceSatisfied,
    bool SignalVerified, bool IsPreview, DateTimeOffset ObservedAt, Guid? Occurrence = null);

public sealed record MeasurementRetention(DateTimeOffset DetailUntil, DateTimeOffset AggregateUntil);

/// <summary>Resolve eligibility from current state at intake and again before persistence.</summary>
public interface IMeasurementEligibility
{
    Task<MeasurementRetention?> CheckAsync(string shareReference, MeasurementContext context, CancellationToken token);
}

public static class MeasurementRules
{
    public static MeasurementRetention? Evaluate(MeasurementPolicy policy, MeasurementState state,
        DateTimeOffset expires, MeasurementContext context, DateTimeOffset now)
    {
        if (!policy.Available || state.Status != MeasurementStatus.Requested ||
            state.PolicyVersion != policy.Version || context.PolicyVersion != policy.Version ||
            context.CollectionVersion != state.CollectionVersion || !context.NoticeSatisfied ||
            (!context.ChoiceSatisfied && !policy.Automatic) || !context.SignalVerified || context.IsPreview ||
            context.ObservedAt > now || context.ObservedAt >= expires || expires <= now ||
            !Compatible(context.Surface, context.Signal) || !state.Requested.HasFlag(context.Signal) ||
            (context.Signal is MeasurementSignals.LinkRequests or MeasurementSignals.PdfLinkRequests) != context.Occurrence.HasValue)
            return null;

        if (context.ObservedAt <= now.AddDays(-policy.DetailDays)) return null;
        var detail = context.ObservedAt.AddDays(policy.DetailDays);
        var aggregate = context.ObservedAt.AddDays(policy.AggregateDays);
        return new(detail < expires ? detail : expires, aggregate < expires ? aggregate : expires);
    }

    private static bool Compatible(MeasurementSurface surface, MeasurementSignals signal) => surface switch
    {
        MeasurementSurface.Web => signal is MeasurementSignals.WebActivity or MeasurementSignals.LinkRequests,
        MeasurementSurface.HostedPdf => signal is MeasurementSignals.ViewerActivity or MeasurementSignals.DownloadRequests,
        MeasurementSurface.DownloadedPdf => signal == MeasurementSignals.PdfLinkRequests,
        _ => false
    };
}
