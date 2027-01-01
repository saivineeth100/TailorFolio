using TailorFolio.Application.Operations;

namespace TailorFolio.Application.Distribution;

public sealed record CreateDistribution(Guid RequestId, Guid Revision, DateTimeOffset ExpiresAt, bool AllowPdfDownload = false, bool PrivateExport = false,
    IReadOnlyList<DistributionLinkChoice>? Links = null, MeasurementSignals Measurement = MeasurementSignals.None);

public sealed record DistributionReference(Guid Id, Guid Revision, string SharePath, DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt, bool PdfReady);

public sealed record DistributionResult(DistributionReference? Saved, string? Error);

public sealed record DistributionPdf(string ViewerPath, string? DownloadPath);

public sealed record DistributionPdfResult(DistributionPdf? Pdf, string? Error);

public interface IDistributions
{
    Task<DistributionResult> CreateAsync(Owner owner, CreateDistribution request, CancellationToken token);
    Task<DistributionPdfResult> RenderPdfAsync(Owner owner, Guid id, CancellationToken token);
    Task<Stream?> ReadOwnerPdfAsync(Owner owner, Guid id, CancellationToken token);
    Task<IReadOnlyList<DistributionReference>?> ListAsync(Owner owner, Guid revision, CancellationToken token, Guid? after = null);
    Task<IReadOnlyList<DistributionLink>?> ReadLinksAsync(Owner owner, Guid id, CancellationToken token);
    Task<bool> DisableLinkAsync(Owner owner, Guid id, Guid occurrence, CancellationToken token);
    Task<MeasurementState?> ReadMeasurementAsync(Owner owner, Guid id, CancellationToken token);
    Task<MeasurementState?> DisableMeasurementAsync(Owner owner, Guid id, CancellationToken token);
    Task<DistributionReference?> RevokeAsync(Owner owner, Guid id, CancellationToken token);
}

public sealed record RecipientPdfAccess(bool AllowDownload);

public interface IRecipientDistributions
{
    Task<PdfLinkTarget?> ResolvePdfLinkAsync(PdfLinkTicket ticket, CancellationToken token);
    Task<string?> ResolveLinkAsync(string reference, CancellationToken token);
    Task<string?> ReadAsync(string reference, CancellationToken token);
    Task<RecipientPdfAccess?> ReadPdfAccessAsync(string reference, CancellationToken token);
    Task<Stream?> ReadPdfAsync(string reference, bool download, CancellationToken token);
}
