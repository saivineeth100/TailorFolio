using TailorFolio.Application.Operations;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Application.Drafts;

/// <summary>Private access to the active document and its exact draft and design versions.</summary>
public sealed record DraftDocumentPreview(DraftDesignVersion Reference, PreviewResult Resolution);

public interface IDraftDocuments
{
    Task<DraftDocumentPreview?> PreviewAsync(Owner owner, Guid id, CancellationToken token);
}
