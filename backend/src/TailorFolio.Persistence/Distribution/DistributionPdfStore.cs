using TailorFolio.Application.Distribution;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Distribution;

internal sealed partial class DistributionStore
{
    public async Task<DistributionPdfResult> RenderPdfAsync(Owner owner, Guid id, CancellationToken token)
    {
        var share = await PreparePdfAsync(owner, id, token);
        if (share is null) return new(null, "NOT_FOUND");
        if (share.PdfReady) return new(PdfReference(share), null);
        if (share.PdfJob is not { } job || !await pdfFiles.StageAsync(job, share.Bundle, token))
            return new(null, "PDF_UNAVAILABLE");

        // Rendering runs outside the owner transaction. Recheck access before activating the staged bytes.
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");
        var current = await ActiveOwned(owner, id).SingleOrDefaultAsync(token);
        if (current is null || current.PdfJob != job) return new(null, "NOT_FOUND");
        if (!current.PdfReady)
            await Owned(owner, id).ExecuteUpdateAsync(update => update.SetProperty(row => row.PdfReady, true), token);
        await tx.CommitAsync(token);
        return new(PdfReference(current), null);
    }

    private async Task<DistributionRow?> PreparePdfAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var share = await ActiveOwned(owner, id).SingleOrDefaultAsync(token);
        if (share is null || share.PdfJob.HasValue) return share;

        var job = Guid.NewGuid();
        await Owned(owner, id).ExecuteUpdateAsync(update => update.SetProperty(row => row.PdfJob, job), token);
        await tx.CommitAsync(token);
        return share with { PdfJob = job };
    }

    public async Task<Stream?> ReadOwnerPdfAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var job = await ActiveOwned(owner, id).Where(share => share.PdfReady)
            .Select(share => share.PdfJob).SingleOrDefaultAsync(token);
        return job is { } assigned ? pdfFiles.Open(assigned) : null;
    }

    public async Task<RecipientPdfAccess?> ReadPdfAccessAsync(string reference, CancellationToken token)
    {
        if (!ValidReference(reference)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        return await ActiveShare(reference).Where(share => share.PdfReady && share.PdfJob.HasValue)
            .Select(share => new RecipientPdfAccess(share.AllowPdfDownload)).SingleOrDefaultAsync(token);
    }

    public async Task<Stream?> ReadPdfAsync(string reference, bool download, CancellationToken token)
    {
        if (!ValidReference(reference)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        var job = await ActiveShare(reference).Where(share => share.PdfReady && (!download || share.AllowPdfDownload))
            .Select(share => share.PdfJob).SingleOrDefaultAsync(token);
        return job is { } assigned ? pdfFiles.Open(assigned) : null;
    }

    private IQueryable<DistributionRow> ActiveOwned(Owner owner, Guid id)
    {
        var now = clock.GetUtcNow();
        return Owned(owner, id).Where(share => share.ExpiresAt > now && share.RevokedAt == null);
    }

    private static DistributionPdf PdfReference(DistributionRow share)
    {
        if (share.PrivateExport) return new("", null);
        var viewer = "/viewer/" + share.Reference;
        return new(viewer + "/file", share.AllowPdfDownload ? viewer + "/download" : null);
    }
}
