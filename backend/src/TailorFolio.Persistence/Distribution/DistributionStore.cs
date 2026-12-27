using System.Security.Cryptography;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Distribution;

internal sealed record DistributionRow(Guid WorkspaceId, Guid Id, Guid Revision, string Reference, string Bundle,
    DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt = null, bool AllowPdfDownload = false, Guid? PdfJob = null, bool PdfReady = false, bool PrivateExport = false);

internal sealed partial class DistributionStore(AccountContext db, TimeProvider clock, ISharePdfFiles pdfFiles, DistributionLinkOrigin linkOrigin) : IDistributions, IRecipientDistributions
{
    private const int SecretBytes = 32;

    public async Task<DistributionResult> CreateAsync(Owner owner, CreateDistribution request, CancellationToken token)
    {
        var choices = LinkChoices(request.Links);
        if (request.RequestId == Guid.Empty || request.Revision == Guid.Empty || choices is null ||
            (request.PrivateExport && (request.AllowPdfDownload || choices.Values.Any(mode => mode != LinkDelivery.Direct))))
            return new(null, "INVALID_DISTRIBUTION");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");

        var expires = DatabaseTime(request.ExpiresAt);
        var prior = await Owned(owner, request.RequestId).SingleOrDefaultAsync(token);
        if (prior is not null)
            return prior.Revision == request.Revision && prior.ExpiresAt == expires && prior.AllowPdfDownload == request.AllowPdfDownload && prior.PrivateExport == request.PrivateExport &&
                await SameChoicesAsync(owner, request.RequestId, choices, token)
                ? new(Result(prior), null) : new(null, "KEY_REUSED");
        if (expires <= clock.GetUtcNow()) return new(null, "INVALID_EXPIRY");

        // Copy only the approved recipient projection. Public reads never query the revision table.
        var bundle = await db.Set<RevisionRow>().AsNoTracking()
            .Where(row => row.WorkspaceId == owner.Workspace && row.Id == request.Revision)
            .Select(row => row.Bundle).SingleOrDefaultAsync(token);
        if (bundle is null) return new(null, "NOT_FOUND");

        if (PlanLinks(owner, request.RequestId, bundle, expires, choices) is not { } plan)
            return new(null, "INVALID_LINK_PLAN");

        var share = new DistributionRow(owner.Workspace, request.RequestId, request.Revision,
            Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(SecretBytes)), plan.Bundle, expires, AllowPdfDownload: request.AllowPdfDownload, PrivateExport: request.PrivateExport);
        db.Add(share);
        db.AddRange(plan.Rows);
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new(Result(share), null);
    }

    public async Task<IReadOnlyList<DistributionReference>?> ListAsync(Owner owner, Guid revision, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token) ||
            !await db.Set<RevisionRow>().AnyAsync(row => row.WorkspaceId == owner.Workspace && row.Id == revision, token))
            return null;
        var rows = await db.Set<DistributionRow>().AsNoTracking()
            .Where(row => row.WorkspaceId == owner.Workspace && row.Revision == revision)
            .OrderByDescending(row => row.ExpiresAt).ThenBy(row => row.Id).Take(50)
            .Select(row => new DistributionReference(row.Id, row.Revision, row.PrivateExport ? "" : "/r/" + row.Reference,
                row.ExpiresAt, row.RevokedAt, row.PdfReady)).ToArrayAsync(token);
        return rows;
    }

    public async Task<DistributionReference?> RevokeAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var row = await Owned(owner, id).SingleOrDefaultAsync(token);
        if (row is null) return null;
        if (row.RevokedAt is not null) return Result(row);

        var revoked = DatabaseTime(clock.GetUtcNow());
        await Owned(owner, id).ExecuteUpdateAsync(update => update.SetProperty(share => share.RevokedAt, revoked), token);
        await tx.CommitAsync(token);
        return Result(row with { RevokedAt = revoked });
    }

    public async Task<string?> ReadAsync(string reference, CancellationToken token)
    {
        if (!ValidReference(reference)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await SetShareReferenceAsync(reference, token);
        return await ActiveShare(reference).Select(share => share.Bundle).SingleOrDefaultAsync(token);
    }

    private static bool ValidReference(string reference) =>
        reference.Length == SecretBytes * 2 && reference.All(char.IsAsciiHexDigitLower);

    private Task<int> SetShareReferenceAsync(string reference, CancellationToken token) =>
        db.Database.ExecuteSqlAsync($"SELECT set_config('app.share_ref', {reference}, true)", token);

    private IQueryable<DistributionRow> ActiveShare(string reference)
    {
        var now = clock.GetUtcNow();
        return db.Set<DistributionRow>().AsNoTracking()
            .Where(share => share.Reference == reference && !share.PrivateExport && share.RevokedAt == null && share.ExpiresAt > now);
    }

    private IQueryable<DistributionRow> Owned(Owner owner, Guid id) => db.Set<DistributionRow>().AsNoTracking()
        .Where(row => row.WorkspaceId == owner.Workspace && row.Id == id);

    private static DateTimeOffset DatabaseTime(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    private static DistributionReference Result(DistributionRow row) =>
        new(row.Id, row.Revision, row.PrivateExport ? "" : "/r/" + row.Reference, row.ExpiresAt, row.RevokedAt, row.PdfReady);
}
