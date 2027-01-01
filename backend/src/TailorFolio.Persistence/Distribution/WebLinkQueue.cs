using TailorFolio.Application.Distribution;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Distribution;

internal sealed record CurrentWebLink(Guid WorkspaceId, Guid Distribution, Guid Occurrence, Guid Revision,
    int PolicyVersion, int CollectionVersion, DateTimeOffset ExpiresAt);

public sealed record WebLinkBatch(int Recorded, int Discarded);

/// <summary>Promotes admitted link signals only while their approved distribution and policy are current.</summary>
public sealed class WebLinkQueue(AccountContext db, TimeProvider clock, MeasurementPolicy policy)
{
    private const int BatchSize = 100;

    public async Task CheckAccessAsync(CancellationToken token)
    {
        await db.Set<CurrentWebLink>().Take(0).ToArrayAsync(token);
        await db.Set<WebLinkRequest>().Where(row => row.Pending && row.DetailUntil < DateTimeOffset.MinValue)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Pending, false), token);
    }

    public async Task<WebLinkBatch> ProcessAsync(CancellationToken token)
    {
        var now = clock.GetUtcNow();
        IQueryable<WebLinkRequest> pending = db.Set<WebLinkRequest>().Where(row => row.Pending);
        var batch = pending.OrderBy(row => row.ObservedAt).ThenBy(row => row.WorkspaceId)
            .ThenBy(row => row.Distribution).ThenBy(row => row.Occurrence).ThenBy(row => row.Intent).Take(BatchSize);
        var current = db.Set<CurrentWebLink>();
        var eligible = pending.Where(row => policy.Available && row.PolicyVersion == policy.Version &&
            (!row.FromPdf || policy.Automatic) &&
            row.DetailUntil > now && current.Any(link => link.WorkspaceId == row.WorkspaceId &&
                link.Distribution == row.Distribution && link.Occurrence == row.Occurrence && link.Revision == row.Revision &&
                link.PolicyVersion == row.PolicyVersion && link.CollectionVersion == row.CollectionVersion &&
                row.AggregateUntil <= link.ExpiresAt && link.ExpiresAt > now));

        // Both operations recheck eligibility at their write statement. Pending stays
        // in the write predicates so a competing worker cannot change a finished row.
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var recorded = await eligible.Where(row => batch.Any(candidate =>
                candidate.WorkspaceId == row.WorkspaceId && candidate.Distribution == row.Distribution &&
                candidate.Occurrence == row.Occurrence && candidate.Intent == row.Intent))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Pending, false), token);
        var discarded = await pending.Where(row => batch.Any(candidate =>
                candidate.WorkspaceId == row.WorkspaceId && candidate.Distribution == row.Distribution &&
                candidate.Occurrence == row.Occurrence && candidate.Intent == row.Intent) &&
            !eligible.Any(candidate => candidate.WorkspaceId == row.WorkspaceId && candidate.Distribution == row.Distribution &&
                candidate.Occurrence == row.Occurrence && candidate.Intent == row.Intent)).ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);
        return new(recorded, discarded);
    }
}
