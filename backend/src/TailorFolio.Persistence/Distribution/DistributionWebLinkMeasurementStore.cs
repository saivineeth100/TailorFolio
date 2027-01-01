using Npgsql;
using TailorFolio.Application.Distribution;
using TailorFolio.Persistence.Operations;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Persistence.Distribution;

internal sealed partial class DistributionStore
{
    public async Task<bool> RecordLinkAsync(string reference, WebNavigationConsent consent, string slot, Guid intent,
        CancellationToken token)
    {
        if (!measurementPolicy.Available || !ValidReference(reference) || intent == Guid.Empty ||
            consent.Navigation == Guid.Empty || slot.Length is not (> 0 and <= 64) ||
            !consent.Scope.Signals.HasFlag(MeasurementSignals.LinkRequests)) return false;

        var scope = consent.Scope;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        await db.SetScopeAsync("app.link_slot", slot, token);
        var observedAt = DatabaseTime(clock.GetUtcNow());
        var match = await (
            from share in MeasurableShare(reference, MeasurementSignals.LinkRequests)
            join link in db.Set<DistributionLinkRow>().AsNoTracking()
                on new { share.WorkspaceId, Distribution = share.Id } equals new { link.WorkspaceId, link.Distribution }
            where share.Id == scope.Distribution && share.Revision == scope.Revision && share.ExpiresAt == scope.ExpiresAt &&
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
        if (match is null || consent.ExpiresAt <= now || DocumentDestinations.Web(match.Destination) is null) return false;

        var context = new MeasurementContext(scope.Distribution, scope.Revision, scope.PolicyVersion, scope.CollectionVersion,
            MeasurementSurface.Web, MeasurementSignals.LinkRequests, NoticeSatisfied: true, ChoiceSatisfied: !measurementPolicy.Automatic,
            SignalVerified: true, IsPreview: false, observedAt, match.Occurrence);
        var retention = MeasurementRules.Evaluate(measurementPolicy, State(match.State, now), match.State.ExpiresAt, context, now);
        if (retention is null) return false;

        db.Add(new WebLinkRequest(match.WorkspaceId, scope.Distribution, match.Occurrence, intent, scope.Revision,
            consent.Navigation, scope.PolicyVersion, scope.CollectionVersion, observedAt, retention.DetailUntil, retention.AggregateUntil, Pending: true));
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
