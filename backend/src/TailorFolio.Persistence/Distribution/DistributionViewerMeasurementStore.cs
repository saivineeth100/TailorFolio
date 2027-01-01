using Npgsql;
using TailorFolio.Application.Distribution;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Distribution;

internal sealed partial class DistributionStore
{
    public async Task<ViewerMeasurementScope?> ReadViewerScopeAsync(string reference, CancellationToken token)
    {
        if (!measurementPolicy.Available || !ValidReference(reference)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        var viewerSignals = MeasurementSignals.ViewerActivity |
            (measurementPolicy.Automatic ? MeasurementSignals.PdfLinkRequests : MeasurementSignals.None);
        return await ActiveShare(reference).Where(row => row.PdfReady && row.PdfJob.HasValue &&
                row.MeasurementDisabledAt == null && row.MeasurementPolicyVersion == measurementPolicy.Version &&
                ((row.MeasurementRequested & viewerSignals) != 0 ||
                    (row.AllowPdfDownload && (row.MeasurementRequested & MeasurementSignals.DownloadRequests) != 0)))
            .Select(row => new ViewerMeasurementScope(row.Id, row.Revision, row.PdfJob ?? Guid.Empty,
                measurementPolicy.Version, row.CollectionVersion, row.ExpiresAt,
                row.MeasurementRequested & (row.AllowPdfDownload
                    ? viewerSignals | MeasurementSignals.DownloadRequests : viewerSignals)))
            .SingleOrDefaultAsync(token);
    }

    public async Task<bool> RecordViewerAsync(string reference, ViewerMeasurementSession session, CancellationToken token)
    {
        if (!measurementPolicy.Available || !ValidReference(reference) || session.Session == Guid.Empty ||
            !session.Scope.Signals.HasFlag(MeasurementSignals.ViewerActivity)) return false;
        var scope = session.Scope;
        var observedAt = DatabaseTime(clock.GetUtcNow());
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        var share = await MeasurableViewerShare(reference)
            .Where(row => row.Id == scope.Distribution && row.Revision == scope.Revision && row.PdfJob == scope.PdfJob)
            .Select(row => new
            {
                row.WorkspaceId,
                Measurement = new MeasurementRow(row.MeasurementRequested, row.MeasurementPolicyVersion,
                    row.CollectionVersion, row.MeasurementDisabledAt, row.ExpiresAt, row.RevokedAt)
            }).SingleOrDefaultAsync(token);
        var now = clock.GetUtcNow();
        if (share is null || session.ExpiresAt <= now || share.Measurement.ExpiresAt != scope.ExpiresAt) return false;

        var context = new MeasurementContext(scope.Distribution, scope.Revision, scope.PolicyVersion, scope.CollectionVersion,
            MeasurementSurface.HostedPdf, MeasurementSignals.ViewerActivity, NoticeSatisfied: true, ChoiceSatisfied: !measurementPolicy.Automatic,
            SignalVerified: true, IsPreview: false, observedAt);
        var retention = MeasurementRules.Evaluate(measurementPolicy, State(share.Measurement, now),
            share.Measurement.ExpiresAt, context, now);
        if (retention is null) return false;

        var request = db.Add(new PdfViewerRequest(share.WorkspaceId, scope.Distribution, session.Session, scope.Revision,
            scope.PdfJob, scope.PolicyVersion, scope.CollectionVersion, observedAt, retention.DetailUntil, retention.AggregateUntil));
        try
        {
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_PdfViewerRequests" })
        {
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.InsufficientPrivilege })
        {
            return false;
        }
        finally
        {
            request.State = EntityState.Detached;
        }
    }

    public async Task<bool> RecordDownloadAsync(string reference, ViewerMeasurementSession session, Guid intent, CancellationToken token)
    {
        if (!measurementPolicy.Available || !ValidReference(reference) || intent == Guid.Empty ||
            !session.Scope.Signals.HasFlag(MeasurementSignals.DownloadRequests)) return false;
        var scope = session.Scope;
        var observedAt = DatabaseTime(clock.GetUtcNow());
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        var share = await MeasurableShare(reference, MeasurementSignals.DownloadRequests)
            .Where(row => row.PdfReady && row.AllowPdfDownload && row.Id == scope.Distribution && row.Revision == scope.Revision && row.PdfJob == scope.PdfJob)
            .Select(row => new
            {
                row.WorkspaceId,
                Measurement = new MeasurementRow(row.MeasurementRequested, row.MeasurementPolicyVersion,
                    row.CollectionVersion, row.MeasurementDisabledAt, row.ExpiresAt, row.RevokedAt)
            }).SingleOrDefaultAsync(token);
        var now = clock.GetUtcNow();
        if (share is null || session.ExpiresAt <= now || share.Measurement.ExpiresAt != scope.ExpiresAt) return false;

        var context = new MeasurementContext(scope.Distribution, scope.Revision, scope.PolicyVersion, scope.CollectionVersion,
            MeasurementSurface.HostedPdf, MeasurementSignals.DownloadRequests, NoticeSatisfied: true, ChoiceSatisfied: !measurementPolicy.Automatic,
            SignalVerified: true, IsPreview: false, observedAt);
        var retention = MeasurementRules.Evaluate(measurementPolicy, State(share.Measurement, now),
            share.Measurement.ExpiresAt, context, now);
        if (retention is null) return false;

        var request = db.Add(new PdfDownloadRequest(share.WorkspaceId, scope.Distribution, intent, scope.Revision,
            scope.PdfJob, scope.PolicyVersion, scope.CollectionVersion, observedAt, retention.DetailUntil, retention.AggregateUntil));
        try
        {
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_PdfDownloadRequests" })
        {
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is NpgsqlException)
        {
            return false;
        }
        finally
        {
            request.State = EntityState.Detached;
        }
    }

    public async Task<bool> RecordPageAsync(string reference, ViewerMeasurementSession session, int page, CancellationToken token)
    {
        if (!session.PageVisibilityAllowed || !measurementPolicy.Available || !ValidReference(reference) ||
            session.Session == Guid.Empty || page < 1 || session.Scope.PolicyVersion != measurementPolicy.Version) return false;
        var scope = session.Scope;
        var count = await pdfFiles.ReadPageCountAsync(scope.PdfJob, token);
        if (count is null || page > count) return false;

        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        await db.SetScopeAsync("app.viewer_session", session.Session.ToString(), token);
        var now = DatabaseTime(clock.GetUtcNow());
        if (session.ExpiresAt <= now) return false;

        var latestStart = now.AddSeconds(-1);
        var share = MeasurableViewerShare(reference).Where(row => row.Id == scope.Distribution &&
            row.Revision == scope.Revision && row.PdfJob == scope.PdfJob &&
            row.CollectionVersion == scope.CollectionVersion && row.ExpiresAt == scope.ExpiresAt);
        var workspace = await db.Set<PdfViewerRequest>().Where(row => row.Distribution == scope.Distribution &&
            row.Session == session.Session && row.ObservedAt <= latestStart && row.DetailUntil > now &&
            share.Any(current => current.WorkspaceId == row.WorkspaceId))
            .Select(row => (Guid?)row.WorkspaceId).SingleOrDefaultAsync(token);
        if (!workspace.HasValue) return false;

        var observation = db.Add(new PdfViewerPage(workspace.Value, scope.Distribution, session.Session, page, now));
        try
        {
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_PdfViewerPages" })
        {
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.InsufficientPrivilege or PostgresErrorCodes.ForeignKeyViolation })
        {
            return false;
        }
        finally
        {
            observation.State = EntityState.Detached;
        }
    }

    private IQueryable<DistributionRow> MeasurableViewerShare(string reference) =>
        MeasurableShare(reference, MeasurementSignals.ViewerActivity).Where(row => row.PdfReady && row.PdfJob.HasValue);
}
