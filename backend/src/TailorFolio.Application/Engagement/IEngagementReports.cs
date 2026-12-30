using TailorFolio.Application.Distribution;
using TailorFolio.Application.Operations;

namespace TailorFolio.Application.Engagement;

public enum EngagementCoverage { TrackingOff, Unavailable, Partial, Covered, NoEligibleActivity }

public sealed record EngagementWindow(DateOnly From, DateOnly Until, string TimeZone, DateTimeOffset Start, DateTimeOffset End)
{
    public static EngagementWindow? Resolve(DateOnly from, DateOnly until, string timeZone)
    {
        if (until.DayNumber - from.DayNumber is < 1 or > 366 || from.Year < 2 || until.Year == 9999 ||
            timeZone.Length is 0 or > 128)
            return null;
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
            var start = Midnight(from, zone);
            var end = Midnight(until, zone);
            return start < end ? new(from, until, zone.Id, start, end) : null;
        }
        catch (TimeZoneNotFoundException) { return null; }
        catch (InvalidTimeZoneException) { return null; }
    }

    private static DateTimeOffset Midnight(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        // A skipped midnight begins at the first valid local time. An ambiguous midnight uses the first occurrence.
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
        if (zone.IsAmbiguousTime(local))
            return new DateTimeOffset(local, zone.GetAmbiguousTimeOffsets(local).Max()).ToUniversalTime();
        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
}

public sealed record EngagementQuery(Guid Revision, Guid? Distribution, Guid? Occurrence,
    EngagementClass? LinkClassification, EngagementWindow Window);

public sealed record DistributionCoverage(Guid Distribution, MeasurementState Measurement, EngagementCoverage Coverage,
    DateTimeOffset? RetainedFrom, bool InsufficientEvidence);

public sealed record LinkEngagement(Guid Distribution, Guid Occurrence, string Label, string Placement, string Host, LinkCounts Counts);

public sealed record EngagementReport(EngagementQuery Filters, string MetricsVersion, string RuleVersion,
    DateTimeOffset AsOf, DateTimeOffset? LatestDecisionAt, long AwaitingClassification,
    IReadOnlyList<DistributionCoverage> Distributions, WebActivityCounts Web, HostedPdfActivityCounts HostedPdf,
    LinkCounts LinkTotals, IReadOnlyList<LinkEngagement> Links);

public sealed record EngagementReportResult(EngagementReport? Report, bool TooLarge = false);

public interface IEngagementReports
{
    Task<EngagementReportResult> ReadAsync(Owner owner, EngagementQuery query, CancellationToken token);
}
