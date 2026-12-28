using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Distribution;

/// <summary>Deletes expired raw web observations using the restricted worker login.</summary>
public sealed class MeasurementCleanup(AccountContext db, TimeProvider clock)
{
    public async Task CheckAccessAsync(CancellationToken token)
    {
        await db.Set<WebPageRequest>().Where(row => row.DetailUntil < DateTimeOffset.MinValue)
            .ExecuteDeleteAsync(token);
    }

    public Task<int> RemoveExpiredAsync(CancellationToken token)
    {
        var now = clock.GetUtcNow();
        return db.Set<WebPageRequest>().Where(row => row.DetailUntil <= now).ExecuteDeleteAsync(token);
    }
}
