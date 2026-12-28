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
        var scope = consent.Scope;
        if (scope.PolicyVersion != measurementPolicy.Version) return false;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        await db.SetScopeAsync("app.web_navigation", consent.Navigation.ToString(), token);
        var now = clock.GetUtcNow();
        if (consent.ExpiresAt <= now) return false;

        var visibleAt = DatabaseTime(now);
        var latestPageRequest = visibleAt - MinimumForegroundInterval;
        var shares = MeasurableWebShare(reference).Where(share => share.Id == scope.Distribution &&
            share.Revision == scope.Revision && share.CollectionVersion == scope.CollectionVersion &&
            share.ExpiresAt == scope.ExpiresAt);
        var requests = db.Set<WebPageRequest>().Where(row => row.Distribution == scope.Distribution &&
            row.Revision == scope.Revision && row.PolicyVersion == scope.PolicyVersion &&
            row.CollectionVersion == scope.CollectionVersion && row.Navigation == consent.Navigation &&
            row.ObservedAt <= latestPageRequest && row.DetailUntil > visibleAt &&
            shares.Any(share => share.WorkspaceId == row.WorkspaceId));

        // The null check makes concurrent reports retain the first accepted time.
        var recorded = await requests.Where(row => row.VisibleAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.VisibleAt, visibleAt), token);
        var accepted = recorded > 0 || await requests.AnyAsync(row => row.VisibleAt != null, token);
        await tx.CommitAsync(token);
        return accepted;
    }

    public async Task<bool> RecordAsync(string reference, WebNavigationConsent consent, CancellationToken token)
    {
        if (!measurementPolicy.Available || !ValidReference(reference) || consent.Navigation == Guid.Empty) return false;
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
        if (share is null || consent.ExpiresAt <= now || share.Measurement.ExpiresAt != scope.ExpiresAt) return false;

        var context = new MeasurementContext(scope.Distribution, scope.Revision, scope.PolicyVersion, scope.CollectionVersion,
            MeasurementSurface.Web, MeasurementSignals.WebActivity, NoticeSatisfied: true, ChoiceSatisfied: true,
            SignalVerified: true, IsPreview: false, observedAt);
        var retention = MeasurementRules.Evaluate(measurementPolicy, State(share.Measurement, now),
            share.Measurement.ExpiresAt, context, now);
        if (retention is null) return false;

        var request = db.Add(new WebPageRequest(share.WorkspaceId, scope.Distribution, consent.Navigation, scope.Revision,
            scope.PolicyVersion, scope.CollectionVersion, observedAt, retention.DetailUntil, retention.AggregateUntil));
        try
        {
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_WebPageRequests" })
        {
            // The protected navigation is the replay key, so concurrent retries keep the first observation.
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.InsufficientPrivilege })
        {
            // The database can reject the insert if the share changed since the live read.
            return false;
        }
        finally
        {
            request.State = EntityState.Detached;
        }
    }
}
