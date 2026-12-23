using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Operations;

public sealed class OperationsStore(AccountContext db, TimeProvider clock) : IOperations
{
    internal static async Task<bool> AuthorizeWebAsync(AccountContext db, Owner owner, TimeProvider clock, CancellationToken token)
    {
        if (owner.Client != "web") return false;
        await db.SetOwnerAsync(owner.Actor, token);
        return await OperationsStore.AuthorizeAsync(db, owner, clock, token) is not null;
    }

    internal static async Task<Workspace?> AuthorizeAsync(AccountContext db, Owner owner, TimeProvider clock, CancellationToken token)
    {
        await db.LockOwnerAsync(owner.Actor, token);
        var now = clock.GetUtcNow();
        return await db.Workspaces.AsNoTracking().SingleOrDefaultAsync(w =>
            w.Id == owner.Workspace && w.OwnerId == owner.Actor &&
            db.Users.Any(u => u.Id == owner.Actor && u.EmailConfirmed && (u.LockoutEnd == null || u.LockoutEnd <= now)) &&
            db.UserRoles.Any(r => r.UserId == owner.Actor && r.RoleId == "User"), token);
    }

    private IQueryable<OperationReceipt> Receipts(string actor, string client) =>
        db.Receipts.AsNoTracking().Where(r => r.Actor == actor && r.Client == client && r.Operation == Commands.Operation);

    private static Receipt Reference(OperationReceipt row) => new(row.Id, row.WorkspaceId, row.Version);

    public async Task<Receipt?> RecoverAsync(string actor, string client, Guid id, CancellationToken token)
    {
        if (client != "web") return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetOwnerAsync(actor, token);
        var row = await Receipts(actor, client).SingleOrDefaultAsync(r => r.Id == id, token);
        if (row is null || await AuthorizeAsync(db, new(actor, row.WorkspaceId, client), clock, token) is null) return null;
        return Reference(row);
    }

    private static Settings Snapshot(PrintDefaults? row) => row is null
        ? Settings.Initial
        : new Settings(row.Version, row.Paper, row.Orientation);

    private async Task<PrintDefaults?> LoadForWriteAsync(Guid workspace, CancellationToken token)
    {
        // A previous command in this scope may predate a change by another connection.
        // Refresh only after taking the owner lock, before checking the expected version.
        var tracked = db.Defaults.Local.FindEntry(workspace);
        if (tracked is null) return await db.Defaults.FindAsync([workspace], token);
        await tracked.ReloadAsync(token);
        return tracked.State == EntityState.Detached ? null : tracked.Entity;
    }

    public async Task<Settings?> ReadAsync(Owner owner, CancellationToken token)
    {
        if (owner.Client != "web") return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetOwnerAsync(owner.Actor, token);
        if (await AuthorizeAsync(db, owner, clock, token) is null) return null;
        return Snapshot(await db.Defaults.AsNoTracking().SingleOrDefaultAsync(d => d.WorkspaceId == owner.Workspace, token));
    }

    public async Task<Outcome> ExecuteAsync(Owner owner, Batch batch, CancellationToken token)
    {
        if (owner.Client != "web") return new(null, "NOT_FOUND");
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetOwnerAsync(owner.Actor, token);
        var workspace = await AuthorizeAsync(db, owner, clock, token);
        if (workspace is null) return new(null, "NOT_FOUND");
        if (batch.Key == Guid.Empty) return new(null, "INVALID_CHANGE");
        var commands = Commands.Normalize(batch);
        var fingerprint = commands.Fingerprint(workspace.Id, batch.ExpectedVersion);
        var prior = await Receipts(owner.Actor, owner.Client)
            .SingleOrDefaultAsync(r => r.WorkspaceId == workspace.Id && r.Key == batch.Key, token);
        if (prior is not null)
        {
            return prior.Fingerprint == fingerprint ? new(Reference(prior), null) : new(null, "KEY_REUSED");
        }
        if (batch.ExpectedVersion is null) return new(null, "VERSION_REQUIRED");
        var defaults = await LoadForWriteAsync(workspace.Id, token);
        var current = Snapshot(defaults);
        if (batch.ExpectedVersion != current.Version) return new(null, "VERSION_MISMATCH");
        var next = commands.Apply(current);
        if (next is null) return new(null, "INVALID_CHANGE");

        var id = Guid.NewGuid();
        var now = clock.GetUtcNow();
        var receipt = new OperationReceipt(workspace.Id, id, owner.Actor, owner.Client, Commands.Operation,
            batch.Key, fingerprint, next.Version, now);
        var updated = new PrintDefaults(workspace.Id, next.Version, next.Paper, next.Orientation);
        if (defaults is null) db.Defaults.Add(updated);
        else db.Entry(defaults).CurrentValues.SetValues(updated);
        db.Receipts.Add(receipt);
        db.Audits.Add(new(workspace.Id, id, owner.Actor, Commands.Operation, next.Version, now));
        db.Events.Add(new(workspace.Id, id, Commands.Operation, next.Version, workspace.PolicyVersion, now));
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new(Reference(receipt), null);
    }
}
