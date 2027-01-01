using System.Security.Cryptography;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Engagement;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Distribution;

internal sealed record DistributionRow(Guid WorkspaceId, Guid Id, Guid Revision, string Reference, string Bundle,
    DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt = null, bool AllowPdfDownload = false, Guid? PdfJob = null, bool PdfReady = false, bool PrivateExport = false)
{
    public MeasurementSignals MeasurementRequested { get; init; }
    public int? MeasurementPolicyVersion { get; init; }
    public int CollectionVersion { get; init; } = 1;
    public DateTimeOffset? MeasurementStartedAt { get; init; }
    public DateTimeOffset? MeasurementDisabledAt { get; init; }
}

internal sealed partial class DistributionStore(AccountContext db, TimeProvider clock, ISharePdfFiles pdfFiles, DistributionLinkOrigin linkOrigin,
    MeasurementPolicy measurementPolicy, IPdfLinkTokens pdfLinks) : IDistributions, IRecipientDistributions, IMeasurementEligibility, IWebMeasurementScopes,
    IWebMeasurementRequests, IViewerMeasurement, IEngagementReports
{
    private const int PageSize = 50;
    private const int SecretBytes = 32;

    private async Task<bool> CanShareAsync(Owner owner, CancellationToken token, Guid? revision = null, Guid? distribution = null)
    {
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return false;
        if (distribution is Guid id)
            revision = await Owned(owner, id).Select(s => (Guid?)s.Revision).SingleOrDefaultAsync(token);
        if (!revision.HasValue) return false;
        var draft = await db.Set<RevisionRow>().Where(r => r.WorkspaceId == owner.Workspace && r.Id == revision)
            .Select(r => (Guid?)r.DraftId).SingleOrDefaultAsync(token);
        if (draft == null || !(await WorkspaceAccess.MapAsync(db, owner, token)).Allows(Capability.Share, draft)) return false;
        await db.SetScopeAsync("app.member_write", owner.Workspace.ToString(), token);
        return true;
    }

    public async Task<DistributionResult> CreateAsync(Owner owner, CreateDistribution request, CancellationToken token)
    {
        var choices = LinkChoices(request.Links);
        if (request.RequestId == Guid.Empty || request.Revision == Guid.Empty || choices is null || (request.Measurement & ~MeasurementSignals.All) != 0 ||
            (request.PrivateExport && (request.AllowPdfDownload || request.Measurement != MeasurementSignals.None || choices.Values.Any(mode => mode != LinkDelivery.Direct))))
            return new(null, "INVALID_DISTRIBUTION");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await CanShareAsync(owner, token, revision: request.Revision)) return new(null, "NOT_FOUND");

        var expires = DatabaseTime(request.ExpiresAt);
        var prior = await Owned(owner, request.RequestId).SingleOrDefaultAsync(token);
        if (prior is not null)
            return prior.Revision == request.Revision && prior.ExpiresAt == expires && prior.AllowPdfDownload == request.AllowPdfDownload && prior.PrivateExport == request.PrivateExport &&
                prior.MeasurementRequested == request.Measurement &&
                await SameChoicesAsync(owner, request.RequestId, choices, token)
                ? new(Result(prior), null) : new(null, "KEY_REUSED");
        var now = clock.GetUtcNow();
        if (expires <= now) return new(null, "INVALID_EXPIRY");

        // Copy only the approved recipient projection. Public reads never query the revision table.
        var bundle = await db.Set<RevisionRow>().AsNoTracking()
            .Where(row => row.WorkspaceId == owner.Workspace && row.Id == request.Revision)
            .Select(row => row.Bundle).SingleOrDefaultAsync(token);
        if (bundle is null) return new(null, "NOT_FOUND");

        if (PlanLinks(owner, request.RequestId, bundle, expires, choices) is not { } plan)
            return new(null, "INVALID_LINK_PLAN");

        if (request.Measurement.HasFlag(MeasurementSignals.PdfLinkRequests) &&
            (!measurementPolicy.Automatic || linkOrigin.Value is null))
            return new(null, "PDF_LINKS_UNAVAILABLE");

        var measured = request.Measurement != MeasurementSignals.None && measurementPolicy.Available;
        var share = new DistributionRow(owner.Workspace, request.RequestId, request.Revision,
            Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(SecretBytes)), plan.Bundle, expires, AllowPdfDownload: request.AllowPdfDownload, PrivateExport: request.PrivateExport)
        {
            MeasurementRequested = request.Measurement,
            MeasurementPolicyVersion = measured ? measurementPolicy.Version : null,
            MeasurementStartedAt = measured ? DatabaseTime(now) : null
        };
        db.Add(share);
        db.AddRange(plan.Rows);
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new(Result(share), null);
    }

    public async Task<IReadOnlyList<DistributionReference>?> ListAsync(Owner owner, Guid revision, CancellationToken token, Guid? after = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await CanShareAsync(owner, token, revision: revision) ||
            !await db.Set<RevisionRow>().AnyAsync(row => row.WorkspaceId == owner.Workspace && row.Id == revision, token))
            return null;
        var shares = db.Set<DistributionRow>().AsNoTracking()
            .Where(row => row.WorkspaceId == owner.Workspace && row.Revision == revision);
        if (after is Guid cursor)
        {
            // Resolve the cursor under the same owner and revision. Preserve database timestamp precision.
            var expiry = await shares.Where(row => row.Id == cursor)
                .Select(row => (DateTimeOffset?)row.ExpiresAt).SingleOrDefaultAsync(token);
            if (expiry is null) return null;
            shares = shares.Where(row => row.ExpiresAt < expiry ||
                (row.ExpiresAt == expiry && row.Id.CompareTo(cursor) > 0));
        }
        var rows = await shares.OrderByDescending(row => row.ExpiresAt).ThenBy(row => row.Id).Take(PageSize)
            .Select(row => new DistributionReference(row.Id, row.Revision, row.PrivateExport ? "" : "/r/" + row.Reference,
                row.ExpiresAt, row.RevokedAt, row.PdfReady)).ToArrayAsync(token);
        return rows;
    }

    public async Task<DistributionReference?> RevokeAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await CanShareAsync(owner, token, distribution: id)) return null;
        var row = await Owned(owner, id).SingleOrDefaultAsync(token);
        if (row is null) return null;
        if (row.RevokedAt is not null) return Result(row);

        var revoked = DatabaseTime(clock.GetUtcNow());
        await OwnedLinks(owner, id).Where(link => link.Mode == LinkDelivery.Unmeasured && !link.Disabled)
            .ExecuteUpdateAsync(update => update.SetProperty(link => link.Disabled, true), token);
        await Owned(owner, id).ExecuteUpdateAsync(update => update.SetProperty(share => share.RevokedAt, revoked), token);
        await tx.CommitAsync(token);
        return Result(row with { RevokedAt = revoked });
    }

    public async Task<string?> ReadAsync(string reference, CancellationToken token)
    {
        if (!ValidReference(reference)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetScopeAsync("app.share_ref", reference, token);
        return await ActiveShare(reference).Select(share => share.Bundle).SingleOrDefaultAsync(token);
    }

    private static bool ValidReference(string reference) =>
        reference.Length == SecretBytes * 2 && reference.All(char.IsAsciiHexDigitLower);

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
