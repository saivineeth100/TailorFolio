using Npgsql;
using TailorFolio.Application.Distribution;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Distribution;

internal sealed partial class DistributionStore
{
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
