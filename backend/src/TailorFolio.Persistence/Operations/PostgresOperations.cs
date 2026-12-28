using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Operations;

/// <summary>PostgreSQL operations requiring an owner-scoped transaction on the calling context.</summary>
internal static class PostgresOperations
{
    // Npgsql cannot express transaction-local RLS settings or locking reads via LINQ.
    internal static Task SetScopeAsync(this AccountContext db, string setting, string value, CancellationToken token)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Scoped access requires a transaction.");

        return db.Database.ExecuteSqlAsync($"SELECT set_config({setting}, {value}, true)", token);
    }

    // Serialize last-admin decisions with deployment bootstrap, including concurrent inserts.
    internal static Task LockMembershipAsync(this AccountContext db, CancellationToken token) =>
        db.Database.ExecuteSqlAsync($"""LOCK TABLE "AspNetUserRoles" IN SHARE ROW EXCLUSIVE MODE""", token);

    internal static Task LockOwnerAsync(this AccountContext db, string actor, CancellationToken token)
    {
        // Identity removes membership before updating the user. Match that order to avoid deadlock.
        // The user lock still serializes first writes when no defaults row exists.
        return db.Database.ExecuteSqlAsync($"""
            SELECT 1 FROM "AspNetUserRoles" WHERE "UserId" = {actor} AND "RoleId" = 'User' FOR SHARE;
            SELECT 1 FROM "AspNetUsers" WHERE "Id" = {actor} FOR UPDATE
            """, token);
    }

    internal static Task<WorkItem?> LockNextWorkAsync(this AccountContext db, Owner owner,
        DateTimeOffset now, int maxAttempts, CancellationToken token) =>
        db.Work.FromSql($"""
            SELECT w.* FROM "Work" w JOIN "Receipts" r USING ("WorkspaceId","Id")
            WHERE w."WorkspaceId" = {owner.Workspace} AND r."Actor" = {owner.Actor} AND r."Client" = {owner.Client}
            AND w."Attempt" < {maxAttempts} AND
                ((w."State" = 'queued' AND w."Available" <= {now}) OR (w."State" = 'running' AND w."Expires" <= {now}))
            ORDER BY w."Available", w."Id", w."Kind" LIMIT 1 FOR UPDATE OF w SKIP LOCKED
            """).AsNoTracking().SingleOrDefaultAsync(token);

    internal static Task LockWorkAsync(this AccountContext db, Lease lease, CancellationToken token) =>
        db.Database.ExecuteSqlAsync($"""
            SELECT 1 FROM "Work" WHERE "WorkspaceId" = {lease.Owner.Workspace} AND "Id" = {lease.Id}
                AND "Kind" = {lease.Kind} FOR UPDATE
            """, token);
}
