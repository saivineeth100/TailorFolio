using TailorFolio.Application.Operations;
using TailorFolio.Domain.Matching;

namespace TailorFolio.Application.Matching;

public enum EvidenceSetting { Unknown, PaidWork, PersonalProject, AssessedCourse, Certificate, Volunteer, SelfStudy }

public sealed record JobSummary(Guid Id, int Version, string Label, string Role, DateOnly Date, string? Company);

public sealed record Job(Guid Id, string Label, string Role, DateOnly Date, string? Company,
    string? Description, Guid[] ExcludedRecords);

public sealed record Evidence(Guid Record, EvidenceSetting Setting, Guid[] Roles, Guid[] Projects, bool Excluded);

public sealed record Revision<T>(int Version, T Value);
public sealed record Edit<T>(Guid RequestId, int ExpectedVersion, T Value);
public sealed record WriteResult(int? Version, string? Error);
public sealed record VocabularyPreview(int Version, Guid[] Affected);

/// <summary>Private owner operations. An application exclusion covers all its forks.
/// Supply the preview version when applying a vocabulary replacement or undo.</summary>
public interface IMatchingContext
{
    Task<IReadOnlyList<JobSummary>?> ListAsync(Owner owner, Guid? after, CancellationToken token);
    Task<Guid[]?> ExclusionsAsync(Owner owner, Guid job, CancellationToken token);
    Task<Revision<Job>?> JobAsync(Owner owner, Guid id, CancellationToken token);
    Task<WriteResult> SaveJobAsync(Owner owner, Edit<Job> edit, CancellationToken token);
    Task<IReadOnlyList<Revision<Evidence>>?> SettingsAsync(Owner owner, CancellationToken token);
    Task<Revision<Evidence>?> EvidenceAsync(Owner owner, Guid record, CancellationToken token);
    Task<WriteResult> SaveEvidenceAsync(Owner owner, Edit<Evidence> edit, CancellationToken token);
    Task<Revision<Vocabulary>?> VocabularyAsync(Owner owner, CancellationToken token);
    Task<VocabularyPreview?> PreviewAsync(Owner owner, Vocabulary proposed, CancellationToken token);
    Task<WriteResult> ApplyAsync(Owner owner, Edit<Vocabulary> edit, CancellationToken token);
    Task<VocabularyPreview?> PreviewUndoAsync(Owner owner, CancellationToken token);
    Task<WriteResult> UndoAsync(Owner owner, Guid requestId, int expectedVersion, CancellationToken token);
}
