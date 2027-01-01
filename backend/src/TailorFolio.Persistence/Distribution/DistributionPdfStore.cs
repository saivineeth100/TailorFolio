using System.Text.Json;
using System.Text.Json.Nodes;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Operations;
using TailorFolio.ResumeEngine.Documents;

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
        if (!await CanShareAsync(owner, token, distribution: id)) return new(null, "NOT_FOUND");
        var current = await ActiveOwned(owner, id).SingleOrDefaultAsync(token);
        if (current is null || current.PdfJob != job) return new(null, "NOT_FOUND");
        if (!current.PdfReady)
            await Owned(owner, id).ExecuteUpdateAsync(update => update.SetProperty(row => row.PdfReady, true), token);
        await tx.CommitAsync(token);
        return new(PdfReference(current), null);
    }

    // Only the PDF annotation targets change. The stored web bundle keeps its approved direct links.
    private async Task<string?> PdfBundleAsync(Owner owner, DistributionRow share, Guid job, CancellationToken token)
    {
        if (!share.MeasurementRequested.HasFlag(MeasurementSignals.PdfLinkRequests) || share.PrivateExport ||
            share.MeasurementDisabledAt.HasValue || !measurementPolicy.Automatic ||
            share.MeasurementPolicyVersion != measurementPolicy.Version) return share.Bundle;
        if (linkOrigin.Value is not { } origin) return null;
        var slots = await OwnedLinks(owner, share.Id).Where(link => link.Mode == LinkDelivery.Direct && !link.Disabled)
            .Select(link => link.Slot).ToHashSetAsync(token);
        var package = JsonNode.Parse(share.Bundle, documentOptions: new() { MaxDepth = 128 });
        if (package?["document"]?["destinations"] is not JsonArray destinations) return null;
        foreach (var entry in destinations)
        {
            if (entry?["handle"]?.GetValue<string>() is not { } slot || !slots.Contains(slot) ||
                entry["destination"]?.GetValue<string>() is not { } value ||
                DocumentDestinations.Web(value) is not { } destination) continue;
            var address = new Uri(destination);
            var ticket = pdfLinks.Protect(new(share.Reference, job, slot));
            entry["destination"] = new Uri(origin, $"/l/pdf/{address.IdnHost}/{ticket}").AbsoluteUri;
        }
        return package.ToJsonString(new() { MaxDepth = 128 });
    }

    public async Task<PdfLinkTarget?> ResolvePdfLinkAsync(PdfLinkTicket ticket, CancellationToken token)
    {
        if (!ValidReference(ticket.Reference)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", ticket.Reference, token);
        var share = await ActiveShare(ticket.Reference)
            .Where(row => row.PdfReady && row.PdfJob == ticket.Job &&
                (row.MeasurementRequested & MeasurementSignals.PdfLinkRequests) != 0)
            .Select(row => new
            {
                row.Bundle,
                row.Id,
                row.Revision,
                row.CollectionVersion,
                row.ExpiresAt,
                row.MeasurementDisabledAt,
                row.MeasurementPolicyVersion
            }).SingleOrDefaultAsync(token);
        if (share is null) return null;
        // Resolve from the frozen inventory even when measurement has since been turned off.
        using var package = JsonDocument.Parse(share.Bundle, new() { MaxDepth = 128 });
        foreach (var link in package.RootElement.GetProperty("document").GetProperty("destinations").EnumerateArray())
        {
            if (link.GetProperty("handle").GetString() != ticket.Slot ||
                link.GetProperty("destination").GetString() is not { } value ||
                DocumentDestinations.Web(value) is not { } destination) continue;
            var eligible = measurementPolicy.Automatic && share.MeasurementDisabledAt is null &&
                share.MeasurementPolicyVersion == measurementPolicy.Version;
            return new(destination, eligible ? new(share.Id, share.Revision, measurementPolicy.Version,
                share.CollectionVersion, share.ExpiresAt, MeasurementSignals.PdfLinkRequests) : null);
        }
        return null;
    }

    private async Task<DistributionRow?> PreparePdfAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await CanShareAsync(owner, token, distribution: id)) return null;
        var share = await ActiveOwned(owner, id).SingleOrDefaultAsync(token);
        if (share is null || share.PdfReady) return share;

        var job = share.PdfJob ?? Guid.NewGuid();
        if (await PdfBundleAsync(owner, share, job, token) is not { } bundle) return null;
        if (!share.PdfJob.HasValue)
            await Owned(owner, id).ExecuteUpdateAsync(update => update.SetProperty(row => row.PdfJob, job), token);
        await tx.CommitAsync(token);
        return share with { PdfJob = job, Bundle = bundle };
    }

    public async Task<Stream?> ReadOwnerPdfAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await CanShareAsync(owner, token, distribution: id)) return null;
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
