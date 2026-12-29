using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Distribution;

/// <summary>Deletes expired recipient observations using the restricted worker login.</summary>
public sealed class MeasurementCleanup(AccountContext db, TimeProvider clock)
{
    public async Task CheckAccessAsync(CancellationToken token)
    {
        await db.Set<WebPageRequest>().Where(row => row.DetailUntil < DateTimeOffset.MinValue)
            .ExecuteDeleteAsync(token);
        await db.Set<WebLinkRequest>().Where(row => row.DetailUntil < DateTimeOffset.MinValue)
            .ExecuteDeleteAsync(token);
        await db.Set<PdfViewerRequest>().Where(row => row.DetailUntil < DateTimeOffset.MinValue)
            .ExecuteDeleteAsync(token);
        await db.Set<PdfDownloadRequest>().Where(row => row.DetailUntil < DateTimeOffset.MinValue)
            .ExecuteDeleteAsync(token);
    }

    public async Task<int> RemoveExpiredAsync(CancellationToken token)
    {
        var now = clock.GetUtcNow();
        var web = await db.Set<WebPageRequest>().Where(row => row.DetailUntil <= now).ExecuteDeleteAsync(token);
        var links = await db.Set<WebLinkRequest>().Where(row => row.DetailUntil <= now).ExecuteDeleteAsync(token);
        var viewer = await db.Set<PdfViewerRequest>().Where(row => row.DetailUntil <= now).ExecuteDeleteAsync(token);
        var downloads = await db.Set<PdfDownloadRequest>().Where(row => row.DetailUntil <= now).ExecuteDeleteAsync(token);
        return web + links + viewer + downloads;
    }
}
