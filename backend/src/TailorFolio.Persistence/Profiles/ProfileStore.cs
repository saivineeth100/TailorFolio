using TailorFolio.Application.Operations;
using TailorFolio.Application.Profiles;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Profiles;

/// <summary>Serialize version checks with other owner writes. Each revision is also its retry receipt.</summary>
public sealed class ProfileStore(AccountContext db, TimeProvider clock) : IProfiles
{
    private const int SchemaVersion = 1;

    private IQueryable<ProfileVersion> Versions(Owner owner) =>
        db.Set<ProfileVersion>().AsNoTracking().Where(v => v.WorkspaceId == owner.Workspace);

    private IQueryable<ProfileRecord> Records(Owner owner) =>
        db.Set<ProfileRecord>().AsNoTracking().Where(r => r.WorkspaceId == owner.Workspace);

    public async Task<ProfileResult> SaveAsync(Owner owner, ProfileEdit edit, CancellationToken token)
    {
        if (edit.Id == Guid.Empty || edit.RequestId == Guid.Empty || edit.ExpectedVersion is < 0 or int.MaxValue ||
            edit.Fields is null || edit.Fields.Length > 100) return new(null, "INVALID_RECORD");
        var fields = edit.Fields.ToArray();
        if (!ProfileRules.Valid(edit.Kind, fields)) return new(null, "INVALID_FIELD");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");
        var records = Records(owner);
        var versions = Versions(owner);
        var record = await records.SingleOrDefaultAsync(r => r.Id == edit.Id, token);
        var prior = await versions.SingleOrDefaultAsync(v => v.Client == owner.Client && v.RequestId == edit.RequestId, token);
        var next = edit.ExpectedVersion + 1;
        var identity = new ProfileRecord(owner.Workspace, edit.Id, edit.Kind, edit.ParentId);
        if (prior is not null)
        {
            if (record == identity && prior.Id == edit.Id && prior.Version == next && prior.ManualOnly == edit.ManualOnly)
            {
                var saved = await Fields(owner, ProfileView.Editor).Where(f => f.Id == edit.Id && f.Version == next)
                    .Select(f => new ProfileField(f.Key, f.Value, f.Visibility, f.ManualOnly, f.Label, f.Descriptive))
                    .ToListAsync(token);
                if (saved.Count == fields.Length && saved.ToHashSet().SetEquals(fields)) return new(new(edit.Id, next), null);
            }
            return new(null, "KEY_REUSED");
        }

        var current = await versions.Where(v => v.Id == edit.Id).MaxAsync(v => (int?)v.Version, token) ?? 0;
        if (current != edit.ExpectedVersion) return new(null, "VERSION_MISMATCH");
        if (record is not null && record != identity) return new(null, "INVALID_RECORD");
        if (edit.ParentId is { } parent)
        {
            var target = await records.SingleOrDefaultAsync(r => r.Id == parent, token);
            if (target is null || !ProfileRules.AllowsParent(edit.Kind, target.Kind)) return new(null, "INVALID_PARENT");
        }

        if (record is null) db.Add(identity);
        AddRevision(db, owner, edit with { Fields = fields }, clock.GetUtcNow());
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new(new(edit.Id, next), null);
    }

    // The caller validates the fields and owns the transaction and version check.
    internal static void AddRevision(AccountContext db, Owner owner, ProfileEdit edit, DateTimeOffset at)
    {
        var version = edit.ExpectedVersion + 1;
        db.Add(new ProfileVersion(owner.Workspace, edit.Id, version, edit.RequestId, owner.Actor,
            owner.Client, at, SchemaVersion, edit.ManualOnly));
        foreach (var field in edit.Fields)
            db.Add(new FieldRow(owner.Workspace, edit.Id, version, field.Key, field.Value,
                field.Visibility, field.ManualOnly, field.Label, field.Descriptive));
    }

    private IQueryable<FieldRow> Fields(Owner owner, ProfileView view)
    {
        var fields = db.Set<FieldRow>().AsNoTracking().Where(f => f.WorkspaceId == owner.Workspace);
        if (view != ProfileView.Editor) fields = fields.Where(f => f.Visibility == Visibility.Eligible);
        if (view == ProfileView.AssistedMatching) fields = fields.Where(f => !f.ManualOnly);
        return fields;
    }

    public async Task<IReadOnlyList<ProfileEntry>?> ReadAsync(Owner owner, ProfileView view, Guid? after, CancellationToken token)
    {
        if (!Enum.IsDefined(view)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return null;
        var versions = Versions(owner);
        // Pick the latest first so hiding a value cannot expose an earlier eligible version.
        var latest = versions.Where(v => !versions.Any(n => n.Id == v.Id && n.Version > v.Version));
        var current = latest;
        var records = Records(owner);
        if (view == ProfileView.AssistedMatching)
        {
            records = records.Where(r => !latest.Any(p => p.Id == r.ParentId && p.ManualOnly));
            current = current.Where(v => !v.ManualOnly);
        }
        if (after is { } cursor) records = records.Where(r => r.Id.CompareTo(cursor) > 0);
        var fields = Fields(owner, view);
        if (view != ProfileView.Editor)
            current = current.Where(v => fields.Any(f => f.Id == v.Id && f.Version == v.Version));
        var page = await Project(records, current, fields).ToListAsync(token);
        await tx.CommitAsync(token);
        return page;
    }

    public async Task<ProfileEntry?> RevisionAsync(Owner owner, Guid id, int version, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return null;
        var entry = await Project(Records(owner).Where(r => r.Id == id),
            Versions(owner).Where(v => v.Version == version), Fields(owner, ProfileView.Editor)).SingleOrDefaultAsync(token);
        await tx.CommitAsync(token);
        return entry;
    }

    private static IQueryable<ProfileEntry> Project(IQueryable<ProfileRecord> records,
        IQueryable<ProfileVersion> versions, IQueryable<FieldRow> fields) =>
        (from record in records
         join version in versions on record.Id equals version.Id
         orderby record.Id
         select new ProfileEntry(record.WorkspaceId, record.Id, record.Kind, record.ParentId, version.Version, version.ManualOnly,
             fields.Where(f => f.Id == record.Id && f.Version == version.Version).OrderBy(f => f.Key)
                 .Select(f => new ProfileField(f.Key, f.Value, f.Visibility, f.ManualOnly, f.Label, f.Descriptive))
                 .ToList())).Take(IProfiles.PageSize);
}
