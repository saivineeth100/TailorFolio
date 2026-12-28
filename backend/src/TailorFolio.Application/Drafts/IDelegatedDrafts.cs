using System.Text.Json.Serialization;
using TailorFolio.Application.Grants;

namespace TailorFolio.Application.Drafts;

public sealed record CreateDelegatedDraft(Guid RequestId, Guid Application, int ExpectedApplicationVersion,
    string Title, DraftSelection[] Selections);

public sealed record DraftOperation(Guid OperationId, string State,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DraftReference? Draft);
public sealed record DraftOperationResult(DraftOperation? Operation, string? Error);

public sealed record DelegatedDraftField(Guid Item, string Key, Guid Record, int SourceVersion, bool Locked,
    bool SourceChanged, string? Text);

public sealed record DelegatedDraft(DraftReference Draft, DelegatedDraftField[] Fields);

public sealed record PlaceDraftComponent(Guid Item, string Component, int Version, string? Placement = null);
public sealed record ArrangeDelegatedDraft(Guid RequestId, int ExpectedVersion, Guid[]? ItemOrder = null,
    PlaceDraftComponent? Component = null);

public sealed record DelegatedPlacement(Guid Item, string Placement, string Component, int Version, bool Active);
public sealed record DelegatedDesign(DraftReference Draft, int DesignVersion, DelegatedPlacement[] Placements);
public sealed record DelegatedValidation(DraftReference Draft, bool Valid, string? Issue);

/// <summary>Private draft operations for the verified actor, client and grant.</summary>
public interface IDelegatedDrafts
{
    Task<DraftOperationResult> CreateAsync(Delegation caller, CreateDelegatedDraft request, CancellationToken token);
    Task<DraftOperationResult> ForkAsync(Delegation caller, Guid parent, ForkDraft request, CancellationToken token);
    Task<DraftOperationResult> ArrangeAsync(Delegation caller, Guid draft, ArrangeDelegatedDraft request,
        CancellationToken token);
    Task<DelegatedDesign?> ReadDesignAsync(Delegation caller, Guid draft, CancellationToken token);
    Task<DelegatedValidation?> ValidateAsync(Delegation caller, Guid draft, CancellationToken token);
    Task<DelegatedDraft?> ReadAsync(Delegation caller, Guid draft, CancellationToken token);
    Task<DraftOperation?> RecoverAsync(Delegation caller, Guid operation, CancellationToken token);
}
