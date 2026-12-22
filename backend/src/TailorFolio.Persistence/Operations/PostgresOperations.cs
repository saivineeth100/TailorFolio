using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Operations;

/// <summary>PostgreSQL operations requiring an owner-scoped transaction on the calling context.</summary>
internal static class PostgresOperations
{
    private const int DispatchBatchSize = 100;

    internal static Task LockOwnerAsync(this AccountContext db, string actor, CancellationToken token)
    {
        // Identity removes membership before updating the user. Match that order to avoid deadlock.
        // The user lock still serializes first writes when no defaults row exists.
        return db.Database.ExecuteSqlAsync($"""
            SELECT 1 FROM "AspNetUserRoles" WHERE "UserId" = {actor} AND "RoleId" = 'User' FOR SHARE;
            SELECT 1 FROM "AspNetUsers" WHERE "Id" = {actor} FOR UPDATE
            """, token);
    }

    // Concurrent dispatchers can select the same event. Resolve conflicts in the insert itself.
    internal static Task DispatchPendingAsync(this AccountContext db, Owner owner, CancellationToken token) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Work" ("WorkspaceId", "Id", "Kind", "State", "Attempt", "Available")
            SELECT e."WorkspaceId", e."Id", e."Kind", 'queued', 0, e."At"
            FROM "Events" e JOIN "Receipts" r USING ("WorkspaceId","Id")
            WHERE e."WorkspaceId" = {owner.Workspace} AND r."Actor" = {owner.Actor} AND r."Client" = {owner.Client}
            AND NOT EXISTS (SELECT 1 FROM "Work" w WHERE w."WorkspaceId" = e."WorkspaceId"
                AND w."Id" = e."Id" AND w."Kind" = e."Kind")
            ORDER BY e."At", e."Id" LIMIT {DispatchBatchSize} ON CONFLICT DO NOTHING
            """, token);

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
