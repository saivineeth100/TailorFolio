using Microsoft.EntityFrameworkCore;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Operations;
using TailorFolio.Infrastructure;
using TailorFolio.Persistence.Distribution;
using TailorFolio.Persistence.Engagement;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Api;

/// <summary>Independent systemd process. Never start HTTP or fall back to the API credential.</summary>
internal static class QueueBatch
{
    public static async Task<int> RunAsync(bool checkOnly, MeasurementPolicy policy)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Worker");
        var directory = Environment.GetEnvironmentVariable("STATE_DIRECTORY");
        if (string.IsNullOrWhiteSpace(connection)) return 1;
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        var token = timeout.Token;
        try
        {
            var options = new DbContextOptionsBuilder<AccountContext>().UseNpgsql(connection).Options;
            await using var monitor = new AccountContext(options);
            var schedule = new WorkerSchedule(monitor, TimeProvider.System);
            var measurement = new MeasurementCleanup(monitor, TimeProvider.System);
            var links = new WebLinkQueue(monitor, TimeProvider.System, policy);
            var classification = new EngagementClassificationBatch(monitor, TimeProvider.System, policy);
            if (checkOnly)
            {
                await schedule.CheckAccessAsync(token);
                await measurement.CheckAccessAsync(token);
                await links.CheckAccessAsync(token);
                await classification.CheckAccessAsync(token);
                return 0;
            }
            if (!Directory.Exists(directory)) return 1;
            var health = await schedule.MeasureAsync(token);
            Console.WriteLine($"queue depth={health.Depth} expired={health.Expired} failed={health.Failed} oldest_seconds={health.OldestSeconds:F0}");
            var objects = new PrivateObjects(directory);
            var worker = Guid.NewGuid().ToString("N");
            var completed = 0;
            foreach (var owner in await schedule.DueAsync(token))
            {
                await using var db = new AccountContext(options);
                var processor = new Processor(new WorkQueue(db, TimeProvider.System));
                if (await processor.RunOnceAsync(owner, worker, objects.StageAsync, token)) completed++;
            }
            Console.WriteLine($"queue completed={completed}");
            await objects.SweepAsync(schedule.FinishedAsync, TimeProvider.System, token);
            var linkBatch = await links.ProcessAsync(token);
            Console.WriteLine($"link measurement recorded={linkBatch.Recorded} discarded={linkBatch.Discarded}");
            await measurement.RemoveExpiredAsync(token);
            var classified = await classification.ProcessAsync(token);
            Console.WriteLine($"engagement classified={classified}");
            return 0;
        }
        catch (Exception)
        {
            Console.Error.WriteLine("Queue batch interrupted. Check database, storage and service timeout.");
            return 1;
        }
    }
}
