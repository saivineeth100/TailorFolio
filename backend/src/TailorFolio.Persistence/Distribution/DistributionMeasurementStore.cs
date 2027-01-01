using TailorFolio.Application.Distribution;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Distribution;

internal sealed partial class DistributionStore
{
    public async Task<MeasurementState?> ReadMeasurementAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await CanShareAsync(owner, token, distribution: id)) return null;
        var state = await ReadMeasurementAsync(Owned(owner, id), token);
        return state is null ? null : State(state, clock.GetUtcNow());
    }

    public async Task<MeasurementState?> DisableMeasurementAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await CanShareAsync(owner, token, distribution: id)) return null;
        var shares = Owned(owner, id);
        var row = await ReadMeasurementAsync(shares, token);
        if (row is null) return null;
        var now = clock.GetUtcNow();
        if (row.Requested == MeasurementSignals.None || row.DisabledAt.HasValue) return State(row, now);

        var disabled = DatabaseTime(now);
        var next = row.CollectionVersion + 1;
        await shares.ExecuteUpdateAsync(update => update.SetProperty(share => share.MeasurementDisabledAt, disabled)
            .SetProperty(share => share.CollectionVersion, next), token);
        await tx.CommitAsync(token);
        return State(row with { DisabledAt = disabled, CollectionVersion = next }, now);
    }

    public async Task<MeasurementRetention?> CheckAsync(string shareReference, MeasurementContext context, CancellationToken token)
    {
        if (!measurementPolicy.Available || !ValidReference(shareReference)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", shareReference, token);
        var shares = ActiveShare(shareReference).Where(row => row.Id == context.Distribution &&
            row.Revision == context.Revision && (context.Surface == MeasurementSurface.Web || row.PdfReady) &&
            (context.Signal != MeasurementSignals.DownloadRequests || row.AllowPdfDownload));
        var row = await ReadMeasurementAsync(shares, token);
        if (row is null) return null;
        var now = clock.GetUtcNow();
        // Link intake validates the approved occurrence together with the recipient proof.
        if (context.Signal is MeasurementSignals.LinkRequests or MeasurementSignals.PdfLinkRequests) return null;
        return MeasurementRules.Evaluate(measurementPolicy, State(row, now), row.ExpiresAt, context, now);
    }

    public async Task<WebMeasurementScope?> ReadWebScopeAsync(string reference, CancellationToken token)
    {
        if (!measurementPolicy.Available || !ValidReference(reference)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        const MeasurementSignals webSignals = MeasurementSignals.WebActivity | MeasurementSignals.LinkRequests;
        return await ActiveShare(reference).Where(row => row.MeasurementDisabledAt == null &&
                row.MeasurementPolicyVersion == measurementPolicy.Version && (row.MeasurementRequested & webSignals) != 0)
            .Select(row => new WebMeasurementScope(row.Id, row.Revision, measurementPolicy.Version,
                row.CollectionVersion, row.ExpiresAt, row.MeasurementRequested & webSignals)).SingleOrDefaultAsync(token);
    }

    private IQueryable<DistributionRow> MeasurableWebShare(string reference) =>
        MeasurableShare(reference, MeasurementSignals.WebActivity);

    private IQueryable<DistributionRow> MeasurableShare(string reference, MeasurementSignals signal) =>
        ActiveShare(reference).Where(row => row.MeasurementDisabledAt == null &&
            row.MeasurementPolicyVersion == measurementPolicy.Version && (row.MeasurementRequested & signal) == signal);

    private sealed record MeasurementRow(MeasurementSignals Requested, int? PolicyVersion, int CollectionVersion,
        DateTimeOffset? DisabledAt, DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt);

    private static Task<MeasurementRow?> ReadMeasurementAsync(IQueryable<DistributionRow> shares, CancellationToken token) =>
        shares.Select(row => new MeasurementRow(row.MeasurementRequested, row.MeasurementPolicyVersion, row.CollectionVersion,
            row.MeasurementDisabledAt, row.ExpiresAt, row.RevokedAt)).SingleOrDefaultAsync(token);

    private MeasurementState State(MeasurementRow row, DateTimeOffset now)
    {
        var status = row.Requested == MeasurementSignals.None ? MeasurementStatus.Off :
            row.DisabledAt.HasValue ? MeasurementStatus.Disabled :
            row.RevokedAt.HasValue || row.ExpiresAt <= now ? MeasurementStatus.Inactive :
            !measurementPolicy.Available || row.PolicyVersion != measurementPolicy.Version ? MeasurementStatus.PolicyUnavailable :
            MeasurementStatus.Requested;
        return new(row.Requested, row.PolicyVersion, row.CollectionVersion, status, row.DisabledAt,
            status == MeasurementStatus.Requested && measurementPolicy.Automatic);
    }
}
