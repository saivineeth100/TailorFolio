using System.Data;
using System.Text.Json;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Engagement;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Engagement;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Distribution;

internal sealed partial class DistributionStore
{
    private const int ReportDistributionLimit = 50;
    private const int ReportObservationLimit = 20_000;

    public async Task<EngagementReportResult> ReadAsync(Owner owner, EngagementQuery query, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        if (!await CanShareAsync(owner, token, revision: query.Revision)) return new(null);
        var bundle = await db.Set<RevisionRow>().AsNoTracking()
            .Where(row => row.WorkspaceId == owner.Workspace && row.Id == query.Revision)
            .Select(row => row.Bundle).SingleOrDefaultAsync(token);
        if (bundle is null) return new(null);

        var copies = await db.Set<DistributionRow>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace &&
                row.Revision == query.Revision && (!query.Distribution.HasValue || row.Id == query.Distribution))
            .OrderBy(row => row.Id).Take(ReportDistributionLimit + 1)
            .Select(row => new ReportCopy(row.Id, row.MeasurementStartedAt,
                new MeasurementRow(row.MeasurementRequested, row.MeasurementPolicyVersion, row.CollectionVersion,
                    row.MeasurementDisabledAt, row.ExpiresAt, row.RevokedAt)))
            .ToArrayAsync(token);
        if (copies.Length > ReportDistributionLimit) return new(null, TooLarge: true);
        if (query.Distribution.HasValue && copies.Length == 0) return new(null);

        var ids = copies.Select(copy => copy.Id).ToArray();
        var now = clock.GetUtcNow();
        var (start, end) = (query.Window.Start, query.Window.End);
        var links = await db.Set<DistributionLinkRow>().AsNoTracking()
            .Where(row => row.WorkspaceId == owner.Workspace && ids.Contains(row.Distribution) &&
                (!query.Occurrence.HasValue || row.Occurrence == query.Occurrence))
            .OrderBy(row => row.Distribution).ThenBy(row => row.Slot)
            .Select(row => new ReportLink(row.Distribution, row.Occurrence, row.Slot, row.Destination)).ToArrayAsync(token);
        if (query.Occurrence.HasValue && links.Length == 0) return new(null);

        var decisions = db.Set<EngagementDecisionRow>().AsNoTracking()
            .Where(row => row.WorkspaceId == owner.Workspace && row.RuleVersion == EngagementClassifier.RuleVersion);
        var web = await (
            from row in db.Set<WebPageRequest>().AsNoTracking()
            where row.WorkspaceId == owner.Workspace && ids.Contains(row.Distribution) &&
                row.ObservedAt < end && row.DetailUntil > now
            join version in decisions on new { row.WorkspaceId, row.Distribution, Navigation = (Guid?)row.Navigation }
                equals new { version.WorkspaceId, version.Distribution, version.Navigation } into versions
            from decision in versions.DefaultIfEmpty()
            select new ReportNavigation(row.Distribution, row.Navigation, row.Session, row.ObservedAt, row.PixelAt, row.VisibleAt,
                (EngagementClass?)decision.Classification, (DateTimeOffset?)decision.DecidedAt))
            .Take(ReportObservationLimit + 1).ToArrayAsync(token);

        var linkRequests = db.Set<WebLinkRequest>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace &&
            ids.Contains(row.Distribution) && (!query.Occurrence.HasValue || row.Occurrence == query.Occurrence) &&
            row.ObservedAt < end && row.DetailUntil > now);
        var clicks = await (
            from row in linkRequests
            where !row.Pending
            join version in decisions on new { row.WorkspaceId, row.Distribution, Occurrence = (Guid?)row.Occurrence, Intent = (Guid?)row.Intent }
                equals new { version.WorkspaceId, version.Distribution, version.Occurrence, version.Intent } into versions
            from decision in versions.DefaultIfEmpty()
            select new ReportClick(row.Distribution, row.Occurrence, row.Intent, row.ObservedAt, row.FromPdf,
                (EngagementClass?)decision.Classification, (DateTimeOffset?)decision.DecidedAt))
            .Take(ReportObservationLimit + 1).ToArrayAsync(token);
        var queued = await linkRequests.Where(row => row.Pending).GroupBy(row => row.Distribution)
            .Select(group => new { Distribution = group.Key, Count = group.LongCount() }).ToDictionaryAsync(
                row => row.Distribution, row => row.Count, token);

        var viewerRows = db.Set<PdfViewerRequest>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace &&
            ids.Contains(row.Distribution) && row.DetailUntil > now);
        var viewers = await viewerRows.Where(row => row.ObservedAt >= start && row.ObservedAt < end)
            .Select(row => new PdfViewerObservation(row.Distribution, row.Session, row.ObservedAt))
            .Take(ReportObservationLimit + 1).ToArrayAsync(token);
        var pages = await (
            from page in db.Set<PdfViewerPage>().AsNoTracking()
            join parent in viewerRows on new { page.WorkspaceId, page.Distribution, page.Session }
                equals new { parent.WorkspaceId, parent.Distribution, parent.Session }
            where page.ObservedAt >= start && page.ObservedAt < end
            select new PdfPageObservation(page.Distribution, page.Session, page.Page, page.ObservedAt))
            .Take(ReportObservationLimit + 1).ToArrayAsync(token);
        var downloads = await db.Set<PdfDownloadRequest>().AsNoTracking()
            .Where(row => row.WorkspaceId == owner.Workspace && ids.Contains(row.Distribution) && row.DetailUntil > now &&
                row.ObservedAt >= start && row.ObservedAt < end)
            .Select(row => new PdfDownloadObservation(row.Distribution, row.Intent, row.ObservedAt))
            .Take(ReportObservationLimit + 1).ToArrayAsync(token);
        if (web.Length > ReportObservationLimit || clicks.Length > ReportObservationLimit || viewers.Length > ReportObservationLimit ||
            pages.Length > ReportObservationLimit || downloads.Length > ReportObservationLimit)
            return new(null, TooLarge: true);
        await tx.CommitAsync(token);

        var missing = web.Where(row => row.Classification == null).Select(row => row.Distribution)
            .Concat(clicks.Where(row => row.Classification == null).Select(row => row.Distribution)).ToHashSet();
        var cutoff = measurementPolicy.Available ? now.AddDays(-measurementPolicy.DetailDays) : now;
        var prior = copies.ToDictionary(copy => copy.Id, copy =>
            copy.Started is { } issued && issued >= cutoff && copy.Measurement.PolicyVersion == measurementPolicy.Version &&
            !missing.Contains(copy.Id) && !queued.ContainsKey(copy.Id)
                ? PriorActivityHistory.Complete : PriorActivityHistory.Incomplete);
        var linkPrior = links.ToDictionary(link => link.Key, link => prior[link.Distribution]);

        var webCounts = ActivitySeries.CountWeb(web.Select(row => new WebNavigationObservation(row.Distribution, row.Navigation,
            row.Session, row.RequestedAt, row.PixelAt, row.VisibleAt, row.Classification ?? EngagementClass.Unknown)), start, end, prior);
        var pdfCounts = ActivitySeries.CountHostedPdf(viewers, pages, downloads, start, end);
        var allCounted = LinkSeries.Recompute(clicks.Select(row => new LinkObservation(new(row.Distribution, row.Occurrence),
            row.Intent, row.ObservedAt, row.Classification ?? EngagementClass.Unknown, row.FromPdf)), start, end, linkPrior);
        var counted = allCounted.Where(row => query.LinkClassification is null ||
            row.Observation.Classification == query.LinkClassification).ToArray();
        var byLink = counted.ToLookup(row => row.Observation.Link);
        var labels = RevisionLinkLabels(bundle);
        var breakdown = links.Select(link =>
        {
            var label = labels.GetValueOrDefault(link.Slot, (link.Slot, link.Slot));
            var host = Uri.TryCreate(link.Destination, UriKind.Absolute, out var address) ? address.IdnHost : "";
            return new LinkEngagement(link.Distribution, link.Occurrence, label.Item1, label.Item2, host,
                LinkSeries.Count(byLink[link.Key].ToArray()));
        }).ToArray();

        var activity = web.Where(row => row.Classification != EngagementClass.Excluded &&
                (row.RequestedAt >= start || row.VisibleAt >= start && row.VisibleAt < end || row.PixelAt >= start && row.PixelAt < end))
            .Select(row => row.Distribution)
            .Concat(allCounted.Select(row => row.Observation.Link.Distribution))
            .Concat(viewers.Select(row => row.Distribution)).Concat(pages.Select(row => row.Distribution))
            .Concat(downloads.Select(row => row.Distribution)).ToHashSet();
        var insufficient = web.Where(row => row.RequestedAt >= start && row.Classification is null or EngagementClass.Unknown)
            .Select(row => row.Distribution)
            .Concat(allCounted.Where(row => row.Observation.Classification == EngagementClass.Unknown)
                .Select(row => row.Observation.Link.Distribution)).ToHashSet();
        var coverage = copies.Select(copy =>
        {
            var state = State(copy.Measurement, now);
            var historyMissing = prior[copy.Id] == PriorActivityHistory.Incomplete ||
                copy.Measurement.DisabledAt < end || copy.Measurement.RevokedAt < end || copy.Measurement.ExpiresAt < end;
            var value = state.Status == MeasurementStatus.Off || state.Status == MeasurementStatus.Disabled && !activity.Contains(copy.Id)
                ? EngagementCoverage.TrackingOff
                : state.Status == MeasurementStatus.PolicyUnavailable ? EngagementCoverage.Unavailable
                : historyMissing ? EngagementCoverage.Partial
                : activity.Contains(copy.Id) ? EngagementCoverage.Covered : EngagementCoverage.NoEligibleActivity;
            return new DistributionCoverage(copy.Id, state, value,
                copy.Started is { } issued ? issued < cutoff ? cutoff : issued : null, insufficient.Contains(copy.Id));
        }).ToArray();

        return new(new EngagementReport(query, "engagement-1", EngagementClassifier.RuleVersion, now,
            web.Select(row => row.DecidedAt).Concat(clicks.Select(row => row.DecidedAt)).Max(),
            queued.Values.Sum() + web.LongCount(row => row.Classification == null) + clicks.LongCount(row => row.Classification == null),
            coverage, webCounts, pdfCounts, LinkSeries.Count(counted), breakdown));
    }

    private static Dictionary<string, (string, string)> RevisionLinkLabels(string bundle)
    {
        using var json = JsonDocument.Parse(bundle, new JsonDocumentOptions { MaxDepth = 128 });
        Dictionary<string, (string, string)> labels = new(StringComparer.Ordinal);
        Stack<JsonElement> nodes = new([json.RootElement.GetProperty("document").GetProperty("root")]);
        while (nodes.TryPop(out var node))
        {
            if (node.TryGetProperty("link", out var link) && link.GetString() is { } slot)
            {
                var label = node.TryGetProperty("text", out var text) ? text.GetString() : null;
                labels.TryAdd(slot, (string.IsNullOrWhiteSpace(label) ? slot : label,
                    node.GetProperty("handle").GetString() ?? slot));
            }
            if (node.TryGetProperty("children", out var children))
                foreach (var child in children.EnumerateArray().Reverse()) nodes.Push(child);
        }
        return labels;
    }

    private sealed record ReportCopy(Guid Id, DateTimeOffset? Started, MeasurementRow Measurement);
    private sealed record ReportLink(Guid Distribution, Guid Occurrence, string Slot, string Destination)
    {
        public LinkOccurrence Key => new(Distribution, Occurrence);
    }

    private sealed record ReportNavigation(Guid Distribution, Guid Navigation, Guid? Session, DateTimeOffset RequestedAt,
        DateTimeOffset? PixelAt, DateTimeOffset? VisibleAt, EngagementClass? Classification, DateTimeOffset? DecidedAt);
    private sealed record ReportClick(Guid Distribution, Guid Occurrence, Guid Intent, DateTimeOffset ObservedAt, bool FromPdf,
        EngagementClass? Classification, DateTimeOffset? DecidedAt);
}
