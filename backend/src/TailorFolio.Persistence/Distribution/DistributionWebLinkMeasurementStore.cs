using Npgsql;
using TailorFolio.Application.Distribution;
using TailorFolio.Persistence.Operations;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Persistence.Distribution;

internal sealed partial class DistributionStore
{
    public Task<bool> RecordPdfLinkAsync(PdfLinkTicket ticket, WebMeasurementScope scope, CancellationToken token) =>
        RecordLinkAsync(ticket.Reference, scope, ticket.Slot, Guid.NewGuid(), Guid.NewGuid(), scope.ExpiresAt, ticket.Job, token);

    public Task<bool> RecordLinkAsync(string reference, WebNavigationConsent consent, string slot, Guid intent,
        CancellationToken token) =>
        RecordLinkAsync(reference, consent.Scope, slot, intent, consent.Navigation, consent.ExpiresAt, null, token);

    private async Task<bool> RecordLinkAsync(string reference, WebMeasurementScope scope, string slot,
        Guid intent, Guid navigation, DateTimeOffset expiresAt, Guid? pdfJob, CancellationToken token)
    {
        var signal = pdfJob.HasValue ? MeasurementSignals.PdfLinkRequests : MeasurementSignals.LinkRequests;
        if (!measurementPolicy.Available || (pdfJob.HasValue && !measurementPolicy.Automatic) || !ValidReference(reference) || intent == Guid.Empty ||
            navigation == Guid.Empty || slot.Length is not (> 0 and <= 64) ||
            !scope.Signals.HasFlag(signal)) return false;

        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        await db.SetScopeAsync("app.link_slot", slot, token);
        if (pdfJob.HasValue) await db.SetScopeAsync("app.pdf_link_job", pdfJob.Value.ToString(), token);
        var observedAt = DatabaseTime(clock.GetUtcNow());
        var match = await (
            from share in MeasurableShare(reference, signal)
            join link in db.Set<DistributionLinkRow>().AsNoTracking()
                on new { share.WorkspaceId, Distribution = share.Id } equals new { link.WorkspaceId, link.Distribution }
            where share.Id == scope.Distribution && share.Revision == scope.Revision && share.ExpiresAt == scope.ExpiresAt &&
                (!pdfJob.HasValue || (share.PdfReady && share.PdfJob == pdfJob)) &&
                link.Slot == slot && link.Mode == LinkDelivery.Direct && !link.Disabled && link.ExpiresAt > observedAt
            select new
            {
                share.WorkspaceId,
                link.Occurrence,
                link.Destination,
                State = new MeasurementRow(share.MeasurementRequested, share.MeasurementPolicyVersion,
                    share.CollectionVersion, share.MeasurementDisabledAt, share.ExpiresAt, share.RevokedAt)
            }).SingleOrDefaultAsync(token);
        var now = clock.GetUtcNow();
        if (match is null || expiresAt <= now || DocumentDestinations.Web(match.Destination) is null) return false;

        var context = new MeasurementContext(scope.Distribution, scope.Revision, scope.PolicyVersion, scope.CollectionVersion,
            pdfJob.HasValue ? MeasurementSurface.DownloadedPdf : MeasurementSurface.Web, signal,
            NoticeSatisfied: true, ChoiceSatisfied: !measurementPolicy.Automatic,
            SignalVerified: true, IsPreview: false, observedAt, match.Occurrence);
        var retention = MeasurementRules.Evaluate(measurementPolicy, State(match.State, now), match.State.ExpiresAt, context, now);
        if (retention is null) return false;

        db.Add(new WebLinkRequest(match.WorkspaceId, scope.Distribution, match.Occurrence, intent, scope.Revision,
            navigation, scope.PolicyVersion, scope.CollectionVersion, observedAt, retention.DetailUntil, retention.AggregateUntil,
            Pending: true, FromPdf: pdfJob.HasValue));
        try
        {
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_WebLinkRequests" })
        {
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is NpgsqlException)
        {
            return false;
        }
    }
}
