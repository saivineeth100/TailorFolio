using TailorFolio.Application.Operations;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Application.Drafts;

/// <summary>Private access to the active document and its exact draft and design versions.</summary>
public sealed record DraftDocumentPreview(DraftDesignVersion Reference, PreviewResult Resolution);

public sealed record DraftCover(int Version, string? Layout, DocumentContent? Document);

public interface IDraftDocuments
{
    Task<DraftCover?> CoverAsync(Owner owner, Guid id, CancellationToken token);
    Task<DraftDocumentPreview?> PreviewAsync(Owner owner, Guid id, CancellationToken token);
}
