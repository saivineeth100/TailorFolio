using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Operations;

public sealed class WorkQueue(AccountContext db, TimeProvider clock) : IWorkQueue
{
    private const int DispatchBatchSize = 100;
    private const int MaxAttempts = 3;
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(2);

    public async Task DispatchAsync(Owner owner, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetOwnerAsync(owner.Actor, token);
        // Serialize dispatchers before checking for missing work. Only new rows are inserted.
        await db.LockOwnerAsync(owner.Actor, token);
        var pending = from e in db.Events
                      join r in db.Receipts on new { e.WorkspaceId, e.Id } equals new { r.WorkspaceId, r.Id }
                      where e.WorkspaceId == owner.Workspace && r.Actor == owner.Actor && r.Client == owner.Client
                          && !db.Work.Any(w => w.WorkspaceId == e.WorkspaceId && w.Id == e.Id && w.Kind == e.Kind)
                      orderby e.At, e.Id, e.Kind
                      select new WorkItem(e.WorkspaceId, e.Id, e.Kind, "queued", 0, e.At, null, null, null, null);
        var batch = await pending.Take(DispatchBatchSize).ToArrayAsync(token);
        db.Work.AddRange(batch);
        await db.SaveChangesAsync(token);
        // Later lease transitions use ExecuteUpdate, which bypasses the change tracker.
        foreach (var item in batch) db.Entry(item).State = EntityState.Detached;
        await tx.CommitAsync(token);
    }

    public async Task<Lease?> ClaimAsync(Owner owner, string worker, CancellationToken token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(worker);
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetOwnerAsync(owner.Actor, token);
        var now = clock.GetUtcNow();
        await db.Work.Where(w => w.WorkspaceId == owner.Workspace && w.State == "running" &&
            w.Attempt >= MaxAttempts && w.Expires <= now).ExecuteUpdateAsync(u => u
            .SetProperty(w => w.State, "failed").SetProperty(w => w.LeaseToken, (Guid?)null), token);
        var item = await db.LockNextWorkAsync(owner, now, MaxAttempts, token);
        Lease? lease = null;
        if (item is not null)
        {
            var source = await db.Events.AsNoTracking().SingleAsync(e => e.WorkspaceId == owner.Workspace &&
                e.Id == item.Id && e.Kind == item.Kind, token);
            if (await IsCurrentAsync(owner, source, token))
            {
                lease = new(owner, item.Id, item.Kind, source.Version, worker, Guid.NewGuid(), item.Attempt + 1);
                await db.Work.Where(w => w.WorkspaceId == owner.Workspace && w.Id == item.Id && w.Kind == item.Kind)
                    .ExecuteUpdateAsync(u => u.SetProperty(w => w.State, "running")
                        .SetProperty(w => w.Attempt, lease.Attempt).SetProperty(w => w.Worker, worker)
                        .SetProperty(w => w.LeaseToken, lease.Token).SetProperty(w => w.Expires, clock.GetUtcNow() + Duration), token);
            }
            else
            {
                await db.Work.Where(w => w.WorkspaceId == owner.Workspace && w.Id == item.Id && w.Kind == item.Kind)
                    .ExecuteUpdateAsync(u => u.SetProperty(w => w.State, "failed"), token);
            }
        }
        await tx.CommitAsync(token);
        return lease;
    }

    private async Task<bool> IsCurrentAsync(Owner owner, OutboxEvent source, CancellationToken token) =>
        (await OperationsStore.AuthorizeAsync(db, owner, clock, token))?.PolicyVersion == source.PolicyVersion &&
        await db.Defaults.AnyAsync(d => d.WorkspaceId == owner.Workspace && d.Version == source.Version, token);

    private IQueryable<WorkItem> Owned(Lease lease, DateTimeOffset now) =>
        db.Work.Where(w => w.WorkspaceId == lease.Owner.Workspace && w.Id == lease.Id && w.Kind == lease.Kind &&
            w.Worker == lease.Worker && w.Attempt == lease.Attempt && w.LeaseToken == lease.Token &&
            w.State == "running" && w.Expires > now && db.Receipts.Any(r => r.WorkspaceId == w.WorkspaceId &&
                r.Id == w.Id && r.Actor == lease.Owner.Actor && r.Client == lease.Owner.Client && r.Version == lease.Version));

    public async Task<bool> CompleteAsync(Lease lease, Guid result, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetOwnerAsync(lease.Owner.Actor, token);
        // Lock in claim order before sampling expiry. A blocked completion cannot outlive its lease.
        await db.LockWorkAsync(lease, token);
        var source = await db.Events.AsNoTracking().SingleOrDefaultAsync(e => e.WorkspaceId == lease.Owner.Workspace &&
            e.Id == lease.Id && e.Kind == lease.Kind, token);
        if (source is null) return false;
        var valid = result != Guid.Empty && await IsCurrentAsync(lease.Owner, source, token);
        var count = await Owned(lease, clock.GetUtcNow()).ExecuteUpdateAsync(u => u
            .SetProperty(w => w.State, valid ? "ready" : "failed")
            .SetProperty(w => w.Result, valid ? result : (Guid?)null)
            .SetProperty(w => w.LeaseToken, (Guid?)null), token);
        await tx.CommitAsync(token);
        return valid && count == 1;
    }

    public async Task FailAsync(Lease lease, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetOwnerAsync(lease.Owner.Actor, token);
        var now = clock.GetUtcNow();
        var retry = now.AddSeconds(Math.Pow(2, Math.Clamp(lease.Attempt, 1, MaxAttempts)));
        await Owned(lease, now).ExecuteUpdateAsync(u => u
            .SetProperty(w => w.State, lease.Attempt < MaxAttempts ? "queued" : "failed")
            .SetProperty(w => w.Available, retry).SetProperty(w => w.LeaseToken, (Guid?)null), token);
        await tx.CommitAsync(token);
    }
}
