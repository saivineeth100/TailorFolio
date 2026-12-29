namespace TailorFolio.Application.Distribution;

/// <summary>Private PDF files keyed only by broker-assigned jobs. A successful stage contains the approved bundle's PDF.</summary>
public interface ISharePdfFiles
{
    Task<bool> StageAsync(Guid job, string bundle, CancellationToken token);
    Stream? Open(Guid job);
    Task<int?> ReadPageCountAsync(Guid job, CancellationToken token);
}
