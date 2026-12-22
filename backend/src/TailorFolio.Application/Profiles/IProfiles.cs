using TailorFolio.Application.Operations;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.Application.Profiles;

public enum ProfileView { Editor, Selection, AssistedMatching }

public sealed record ProfileEdit(Guid RequestId, Guid Id, int ExpectedVersion, RecordKind Kind,
    ProfileField[] Fields, Guid? ParentId = null, bool ManualOnly = false);

public sealed record SavedProfile(Guid Id, int Version);
public sealed record ProfileResult(SavedProfile? Saved, string? Error);

public sealed record ProfileEntry(Guid Workspace, Guid Id, RecordKind Kind, Guid? ParentId, int Version,
    bool ManualOnly, IReadOnlyList<ProfileField> Fields)
{
    public SourceVersion Source(FieldKey key)
    {
        if (!Fields.Any(f => f.Key == key.Value)) throw new ArgumentException("Field unavailable.", nameof(key));
        var record = new MasterRecordId(Workspace.ToString(), Id.ToString());
        return new SourceVersion(new MasterFieldId(record, key), Version);
    }
}

/// <summary>Owner operations only. The trusted adapter chooses the purpose before fetching any values.</summary>
public interface IProfiles
{
    const int PageSize = 50;

    Task<ProfileResult> SaveAsync(Owner owner, ProfileEdit edit, CancellationToken token);
    Task<IReadOnlyList<ProfileEntry>?> ReadAsync(Owner owner, ProfileView view, Guid? after, CancellationToken token);
    Task<ProfileEntry?> RevisionAsync(Owner owner, Guid id, int version, CancellationToken token);
}
