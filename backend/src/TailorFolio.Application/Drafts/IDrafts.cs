using TailorFolio.Application.Operations;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.Application.Drafts;

/// <summary>Field keys refer to one record at the selected master version.</summary>
public sealed record DraftSelection(Guid Record, int Version, string[] Fields);
public sealed record CreateDraft(Guid RequestId, string Title, Guid? Application, DraftSelection[] Selections, string[] OriginalText);
public sealed record ForkDraft(Guid RequestId, string Title, int ExpectedVersion);
public sealed record DraftReference(Guid Id, int Version);
public sealed record DraftResult(DraftReference? Saved, string? Error);
public sealed record DraftSummary(Guid Id, int Version, string Title, Guid? Application, int? ApplicationVersion,
    Guid? Parent, int? ParentVersion, DateTimeOffset Created);
public sealed record DraftField(DraftFieldId Target, SourceVersion? Source, string Text);
public sealed record DraftSnapshot(DraftSummary Draft, DraftField[] Fields);
public sealed record DraftDifference(DraftField? Left, DraftField? Right);
public sealed record DraftComparison(DraftSummary Left, DraftSummary Right, DraftDifference[] Differences);

/// <summary>Owner-only private drafts. A retry with the same request ID returns the original draft.</summary>
public interface IDrafts
{
    const int PageSize = 50;

    Task<IReadOnlyList<DraftSummary>?> ListAsync(Owner owner, Guid? after, CancellationToken token);
    Task<DraftResult> CreateAsync(Owner owner, CreateDraft request, CancellationToken token);
    Task<DraftResult> ForkAsync(Owner owner, Guid parent, ForkDraft request, CancellationToken token);
    Task<DraftSnapshot?> ReadAsync(Owner owner, Guid id, CancellationToken token);
    Task<DraftComparison?> CompareAsync(Owner owner, Guid left, Guid right, CancellationToken token);
}
