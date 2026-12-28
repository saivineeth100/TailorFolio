using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Operations;

public sealed record QueueHealth(long Depth, long Expired, long Failed, double OldestSeconds);

/// <summary>Read only the worker role's cross-workspace scheduling projection.</summary>
public sealed class WorkerSchedule(AccountContext db, TimeProvider clock)
{
    private const int BatchSize = 100;

    /// <summary>Verify both restricted views without reading or claiming any jobs.</summary>
    public async Task CheckAccessAsync(CancellationToken token)
    {
        await db.Set<ScheduledJob>().Take(0).ToArrayAsync(token);
        await db.Set<FinishedJob>().Take(0).ToArrayAsync(token);
    }

    public Task<List<Owner>> DueAsync(CancellationToken token)
    {
        var now = clock.GetUtcNow();
        return db.Set<ScheduledJob>().Where(job => job.State != "failed" && job.Due <= now)
            .GroupBy(job => new { job.Actor, job.Workspace, job.Client })
            .OrderBy(group => group.Min(job => job.Due))
            .ThenBy(group => group.Key.Workspace).ThenBy(group => group.Key.Client)
            .Take(BatchSize)
            .Select(group => new Owner(group.Key.Actor, group.Key.Workspace, group.Key.Client))
            .ToListAsync(token);
    }

    public Task<Dictionary<Guid, Guid?>> FinishedAsync(Guid[] jobs, CancellationToken token) =>
        db.Set<FinishedJob>().Where(job => jobs.Contains(job.Id))
            .ToDictionaryAsync(job => job.Id, job => job.Result, token);

    public async Task<QueueHealth> MeasureAsync(CancellationToken token)
    {
        var now = clock.GetUtcNow();
        var totals = await db.Set<ScheduledJob>().GroupBy(job => 1)
            .Select(group => new
            {
                Depth = group.LongCount(job => job.State != "failed"),
                Expired = group.LongCount(job => job.State == "running" && job.Due <= now),
                Failed = group.LongCount(job => job.State == "failed"),
                Oldest = group.Min(job => job.State != "failed" ? (DateTimeOffset?)job.At : null)
            }).SingleOrDefaultAsync(token);
        if (totals is null) return new(0, 0, 0, 0);
        return new(totals.Depth, totals.Expired, totals.Failed, Math.Max(0, (now - (totals.Oldest ?? now)).TotalSeconds));
    }
}
