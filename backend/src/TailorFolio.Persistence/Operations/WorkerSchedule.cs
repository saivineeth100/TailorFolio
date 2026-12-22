using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Operations;

internal sealed record FinishedJob(Guid Id, Guid? Result);
public sealed record QueueHealth(long Depth, long Expired, long Failed, double OldestSeconds);

/// <summary>Read only the worker role's cross-workspace scheduling projection.</summary>
public sealed class WorkerSchedule(AccountContext db, TimeProvider clock)
{
    private const int BatchSize = 100;

    public Task<List<Owner>> DueAsync(CancellationToken token) =>
        db.Database.SqlQuery<Owner>($"""
            SELECT "Actor", "Workspace", "Client" FROM public.worker_schedule
            WHERE "State" <> 'failed' AND "Due" <= {clock.GetUtcNow()}
            GROUP BY "Actor", "Workspace", "Client"
            ORDER BY min("Due"), "Workspace", "Client" LIMIT {BatchSize}
            """).ToListAsync(token);

    public async Task<Dictionary<Guid, Guid?>> FinishedAsync(Guid[] jobs, CancellationToken token) =>
        await db.Database.SqlQuery<FinishedJob>($"""
            SELECT "Id", "Result" FROM public.worker_finished WHERE "Id" = ANY({jobs})
            """).ToDictionaryAsync(job => job.Id, job => job.Result, token);

    public Task<QueueHealth> MeasureAsync(CancellationToken token)
    {
        var now = clock.GetUtcNow();
        return db.Database.SqlQuery<QueueHealth>($"""
            SELECT count(*) FILTER (WHERE "State" <> 'failed') AS "Depth",
                   count(*) FILTER (WHERE "State" = 'running' AND "Due" <= {now}) AS "Expired",
                   count(*) FILTER (WHERE "State" = 'failed') AS "Failed",
                   greatest(0, extract(epoch FROM ({now} - min("At") FILTER (WHERE "State" <> 'failed'))))::float8 AS "OldestSeconds"
            FROM public.worker_schedule
            """).SingleAsync(token);
    }
}
