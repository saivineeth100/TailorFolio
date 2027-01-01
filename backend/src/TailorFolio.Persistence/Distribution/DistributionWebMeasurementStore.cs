using Npgsql;
using TailorFolio.Application.Distribution;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Distribution;

internal sealed partial class DistributionStore
{
    private static readonly TimeSpan MinimumForegroundInterval = TimeSpan.FromSeconds(1);

    public async Task<bool> RecordVisibilityAsync(string reference, WebNavigationConsent consent, CancellationToken token)
    {
        if (!measurementPolicy.Available || !ValidReference(reference) || consent.Navigation == Guid.Empty) return false;
        if (consent.Scope.PolicyVersion != measurementPolicy.Version) return false;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        await db.SetScopeAsync("app.web_navigation", consent.Navigation.ToString(), token);
        var now = clock.GetUtcNow();
        if (consent.ExpiresAt <= now) return false;

        var visibleAt = DatabaseTime(now);
        var latestPageRequest = visibleAt - MinimumForegroundInterval;
        var requests = CurrentRequests(reference, consent)
            .Where(row => row.ObservedAt <= latestPageRequest && row.DetailUntil > visibleAt);

        // The null check makes concurrent reports retain the first accepted time.
        var recorded = await requests.Where(row => row.VisibleAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.VisibleAt, visibleAt), token);
        var accepted = recorded > 0 || await requests.AnyAsync(row => row.VisibleAt != null, token);
        await tx.CommitAsync(token);
        return accepted;
    }

    public async Task RecordPixelAsync(string reference, WebNavigationConsent consent, CancellationToken token)
    {
        if (!measurementPolicy.PixelAvailable || !consent.PixelAllowed || !ValidReference(reference) ||
            consent.Navigation == Guid.Empty || consent.Scope.PolicyVersion != measurementPolicy.Version) return;

        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        await db.SetScopeAsync("app.web_navigation", consent.Navigation.ToString(), token);
        var now = clock.GetUtcNow();
        if (consent.ExpiresAt <= now) return;

        var pixelAt = DatabaseTime(now);
        await CurrentRequests(reference, consent)
            .Where(row => row.PixelAt == null && row.ObservedAt <= pixelAt && row.DetailUntil > pixelAt)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.PixelAt, pixelAt), token);
        await tx.CommitAsync(token);
    }

    private IQueryable<WebPageRequest> CurrentRequests(string reference, WebNavigationConsent consent)
    {
        var scope = consent.Scope;
        var shares = MeasurableWebShare(reference).Where(share => share.Id == scope.Distribution &&
            share.Revision == scope.Revision && share.CollectionVersion == scope.CollectionVersion &&
            share.ExpiresAt == scope.ExpiresAt);
        return db.Set<WebPageRequest>().Where(row => row.Distribution == scope.Distribution &&
            row.Revision == scope.Revision && row.PolicyVersion == scope.PolicyVersion &&
            row.CollectionVersion == scope.CollectionVersion && row.Navigation == consent.Navigation &&
            shares.Any(share => share.WorkspaceId == row.WorkspaceId));
    }

    public async Task<WebPageRequestReceipt?> RecordAsync(string reference, WebNavigationConsent consent, CancellationToken token)
    {
        if (!measurementPolicy.Available || !ValidReference(reference) || consent.Navigation == Guid.Empty) return null;
        var scope = consent.Scope;
        var observedAt = DatabaseTime(clock.GetUtcNow());
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        var share = await ActiveShare(reference)
            .Where(row => row.Id == scope.Distribution && row.Revision == scope.Revision)
            .Select(row => new
            {
                row.WorkspaceId,
                Measurement = new MeasurementRow(row.MeasurementRequested, row.MeasurementPolicyVersion,
                    row.CollectionVersion, row.MeasurementDisabledAt, row.ExpiresAt, row.RevokedAt)
            }).SingleOrDefaultAsync(token);
        var now = clock.GetUtcNow();
        if (share is null || consent.ExpiresAt <= now || share.Measurement.ExpiresAt != scope.ExpiresAt) return null;

        var context = new MeasurementContext(scope.Distribution, scope.Revision, scope.PolicyVersion, scope.CollectionVersion,
            MeasurementSurface.Web, MeasurementSignals.WebActivity, NoticeSatisfied: true, ChoiceSatisfied: !measurementPolicy.Automatic,
            SignalVerified: true, IsPreview: false, observedAt);
        var retention = MeasurementRules.Evaluate(measurementPolicy, State(share.Measurement, now),
            share.Measurement.ExpiresAt, context, now);
        if (retention is null) return null;

        var session = consent.Session is { } continuation && continuation.ExpiresAt > observedAt
            ? continuation.Id : consent.Navigation;
        var request = db.Add(new WebPageRequest(share.WorkspaceId, scope.Distribution, consent.Navigation, scope.Revision,
            scope.PolicyVersion, scope.CollectionVersion, observedAt, retention.DetailUntil, retention.AggregateUntil,
            Session: session));
        try
        {
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return new(session, observedAt);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_WebPageRequests" })
        {
            // Correlate retries to the session and observation time of the winning insert.
            await db.SetScopeAsync("app.web_navigation", consent.Navigation.ToString(), token);
            return await db.Set<WebPageRequest>().Where(row => row.WorkspaceId == share.WorkspaceId &&
                row.Distribution == scope.Distribution && row.Navigation == consent.Navigation &&
                row.Revision == scope.Revision && row.PolicyVersion == scope.PolicyVersion &&
                row.CollectionVersion == scope.CollectionVersion && row.DetailUntil > now)
                .Select(row => new WebPageRequestReceipt(row.Session, row.ObservedAt)).SingleOrDefaultAsync(token);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.InsufficientPrivilege })
        {
            // The database can reject the insert if the share changed since the live read.
            return null;
        }
        finally
        {
            request.State = EntityState.Detached;
        }
    }
}
