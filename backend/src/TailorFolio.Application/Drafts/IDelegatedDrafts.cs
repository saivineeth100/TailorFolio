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

/// <summary>Private draft operations for the verified actor, client and grant.</summary>
public interface IDelegatedDrafts
{
    Task<DraftOperationResult> CreateAsync(Delegation caller, CreateDelegatedDraft request, CancellationToken token);
    Task<DelegatedDraft?> ReadAsync(Delegation caller, Guid draft, CancellationToken token);
    Task<DraftOperation?> RecoverAsync(Delegation caller, Guid operation, CancellationToken token);
}
