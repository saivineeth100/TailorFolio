using System.Text.Json.Serialization;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Catalog;
using TailorFolio.ResumeEngine.Designs;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Application.Drafts;

public sealed record RevisionField(Guid Item, string Field);
public sealed record ReviewRevision(RevisionField[]? ApprovedManual = null, PaperSize? Paper = null);
public sealed record FreezeRevision(Guid RequestId, int ExpectedDraftVersion, int ExpectedDesignVersion, string Approval,
    RevisionField[]? ApprovedManual = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PaperSize? Paper { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }
}
public sealed record RestoreRevision(Guid RequestId, string Title)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool UpgradeComponents { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RevisionComponentRepair[]? Repairs { get; init; }
}
public sealed record PreviewRevisionRestore(bool UpgradeComponents = true, RevisionComponentRepair[]? Repairs = null);
public sealed record RevisionComponentRepair(string Node, int Version);
public sealed record RevisionRestoreIssue(string Code, string Message, string? Node = null, ComponentKey? Component = null);
public sealed record RevisionRestorePreview(ComponentUpgrade[] Changes, RevisionRestoreIssue? Issue);
public sealed record RevisionSummary(Guid Id, Guid Draft, int Number, int DraftVersion, int DesignVersion, DateTimeOffset Created,
    string? Name = null);
public sealed record RenameRevision(string? ExpectedName, string? Name);
public sealed record RevisionResult(RevisionSummary? Saved, string? Error);

/// <summary>Versioned input to controlled rendering. Logical link handles are scoped to this document.</summary>
public sealed record RevisionBundle(int FormatVersion, DocumentContent Document);

/// <summary>An owner review of exactly what will be frozen. Approval is absent while a blocking issue remains.</summary>
public sealed record RevisionReview(DraftDesignVersion Reference, RevisionBundle? Recipient,
    DocumentDiagnostic[] Diagnostics, string? Approval, string? Error);

public sealed record RevisionSource(string Field, int Version, bool Recipient);
public sealed record RevisionImpact(RevisionSummary Revision, RevisionSource[] Sources);

/// <summary>Owner-only revision history. Freezing stores the approved recipient input and private restoration data atomically.</summary>
public interface IDraftRevisions
{
    const int PageSize = 50;
    const int MaxNameLength = 100;

    Task<RevisionReview?> ReviewAsync(Owner owner, Guid draft, ReviewRevision request, CancellationToken token);
    Task<RevisionResult> FreezeAsync(Owner owner, Guid draft, FreezeRevision request, CancellationToken token);
    Task<RevisionResult> RenameAsync(Owner owner, Guid draft, Guid revision, RenameRevision request, CancellationToken token);
    Task<IReadOnlyList<RevisionSummary>?> ListRevisionsAsync(Owner owner, Guid draft, int? before, CancellationToken token);
    Task<RevisionBundle?> ReadBundleAsync(Owner owner, Guid draft, Guid revision, CancellationToken token);
    Task<RevisionRestorePreview?> PreviewRestoreAsync(Owner owner, Guid draft, Guid revision, PreviewRevisionRestore request,
        CancellationToken token);
    Task<DraftResult> RestoreAsync(Owner owner, Guid draft, Guid revision, RestoreRevision request, CancellationToken token);
    Task<IReadOnlyList<RevisionImpact>?> ImpactAsync(Owner owner, Guid record, Guid? after, CancellationToken token);
}
