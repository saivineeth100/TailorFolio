using TailorFolio.Application.Matching;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Matching;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Matching;

/// <summary>Owner-only snapshots. Each immutable version also serves as the request receipt.</summary>
public sealed class MatchingStore(AccountContext db, TimeProvider clock) : IMatchingContext
{
    private const int PageSize = 50;
    private const int LabelLimit = 160;
    private const int JobTextLimit = 100000;

    private async Task<T?> ReadAsync<T>(Owner owner, Func<Task<T?>> read, CancellationToken token) where T : class
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        return await read();
    }

    private async Task<WriteResult> WriteAsync<T>(Owner owner, Edit<T> edit, Func<int, Task<WriteResult>> stage,
        CancellationToken token)
    {
        if (edit.RequestId == Guid.Empty || edit.ExpectedVersion is < 0 or int.MaxValue) return new(null, "INVALID_EDIT");
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");
        var result = await stage(edit.ExpectedVersion + 1);
        if (result.Error is not null) return result;
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return result;
    }

    private static WriteResult Replay(int version, bool identical) =>
        identical ? new(version, null) : new(null, "KEY_REUSED");

    private static bool Text(string? text, int limit) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= limit && !text.Contains('\0');

    private IQueryable<ProfileRecord> Records(Owner owner) =>
        db.Set<ProfileRecord>().AsNoTracking().Where(x => x.WorkspaceId == owner.Workspace);

    private async Task<bool> OwnedAsync(Owner owner, Guid[] ids, CancellationToken token) =>
        ids.Length == 0 || await Records(owner).CountAsync(x => ids.Contains(x.Id), token) == ids.Length;

    private IQueryable<JobVersion> Jobs(Owner owner) =>
        db.Set<JobVersion>().AsNoTracking().Where(x => x.WorkspaceId == owner.Workspace);

    public Task<IReadOnlyList<JobSummary>?> ListAsync(Owner owner, Guid? after, CancellationToken token) =>
        ReadAsync<IReadOnlyList<JobSummary>>(owner, async () =>
        {
            var all = Jobs(owner);
            var current = all.Where(j => !all.Any(n => n.Id == j.Id && n.Version > j.Version));
            if (after is { } cursor) current = current.Where(j => j.Id.CompareTo(cursor) > 0);
            return await current.OrderBy(j => j.Id).Take(PageSize)
                .Select(j => new JobSummary(j.Id, j.Version, j.Label, j.Role, j.Date, j.Company)).ToListAsync(token);
        }, token);

    public Task<Guid[]?> ExclusionsAsync(Owner owner, Guid job, CancellationToken token) =>
        ReadAsync<Guid[]>(owner, async () =>
        {
            var excluded = await Jobs(owner).Where(j => j.Id == job).OrderByDescending(j => j.Version)
                .Select(j => j.ExcludedRecords).FirstOrDefaultAsync(token);
            if (excluded is null) return null;
            var settings = Settings(owner);
            var global = await settings.Where(s => s.Excluded &&
                !settings.Any(n => n.Record == s.Record && n.Version > s.Version)).Select(s => s.Record).ToListAsync(token);
            return global.Union(excluded).Order().ToArray();
        }, token);

    public Task<Revision<Job>?> JobAsync(Owner owner, Guid id, CancellationToken token) =>
        ReadAsync(owner, () => Jobs(owner).Where(x => x.Id == id).OrderByDescending(x => x.Version)
            .Select(x => new Revision<Job>(x.Version, new Job(x.Id, x.Label, x.Role, x.Date, x.Company,
                x.Description, x.ExcludedRecords))).FirstOrDefaultAsync(token), token);

    public Task<WriteResult> SaveJobAsync(Owner owner, Edit<Job> edit, CancellationToken token)
    {
        var job = edit.Value;
        if (job is null || job.Id == Guid.Empty || !Text(job.Label, LabelLimit) || !Text(job.Role, LabelLimit) ||
            job.Date == default || job.Company is not null && !Text(job.Company, LabelLimit) ||
            job.Description is not null && !Text(job.Description, JobTextLimit) || job.ExcludedRecords is null)
            return Task.FromResult(new WriteResult(null, "INVALID_JOB"));
        var excluded = job.ExcludedRecords.Order().ToArray();
        return WriteAsync(owner, edit, async next =>
        {
            var jobs = Jobs(owner);
            var prior = await jobs.SingleOrDefaultAsync(x => x.RequestId == edit.RequestId, token);
            if (prior is not null)
                return Replay(prior.Version, prior.Id == job.Id && prior.Version == next && prior.Label == job.Label &&
                    prior.Role == job.Role && prior.Company == job.Company && prior.Description == job.Description &&
                    prior.Date == job.Date && prior.ExcludedRecords.SequenceEqual(excluded));
            var version = await jobs.Where(x => x.Id == job.Id).MaxAsync(x => (int?)x.Version, token) ?? 0;
            if (version != edit.ExpectedVersion) return new(null, "VERSION_MISMATCH");
            if (!await OwnedAsync(owner, excluded, token)) return new(null, "INVALID_RECORD");
            db.Add(new JobVersion(owner.Workspace, job.Id, next, edit.RequestId, clock.GetUtcNow(), job.Label,
                job.Role, job.Date, job.Company, job.Description, excluded));
            return new(next, null);
        }, token);
    }

    private IQueryable<EvidenceVersion> Settings(Owner owner) =>
        db.Set<EvidenceVersion>().AsNoTracking().Where(x => x.WorkspaceId == owner.Workspace);

    public Task<IReadOnlyList<Revision<Evidence>>?> SettingsAsync(Owner owner, CancellationToken token) =>
        ReadAsync<IReadOnlyList<Revision<Evidence>>>(owner, async () =>
        {
            var settings = Settings(owner);
            return await settings.Where(x => !settings.Any(n => n.Record == x.Record && n.Version > x.Version))
                .Select(x => new Revision<Evidence>(x.Version, new Evidence(x.Record, x.Setting, x.Roles,
                    x.Projects, x.Excluded))).ToListAsync(token);
        }, token);

    public Task<Revision<Evidence>?> EvidenceAsync(Owner owner, Guid record, CancellationToken token) =>
        ReadAsync(owner, () => Settings(owner).Where(x => x.Record == record).OrderByDescending(x => x.Version)
            .Select(x => new Revision<Evidence>(x.Version, new Evidence(x.Record, x.Setting, x.Roles,
                x.Projects, x.Excluded))).FirstOrDefaultAsync(token), token);

    public Task<WriteResult> SaveEvidenceAsync(Owner owner, Edit<Evidence> edit, CancellationToken token)
    {
        var value = edit.Value;
        if (value is null || !Enum.IsDefined(value.Setting) || value.Roles is null || value.Projects is null)
            return Task.FromResult(new WriteResult(null, "INVALID_EVIDENCE"));
        var roles = value.Roles.Order().ToArray();
        var projects = value.Projects.Order().ToArray();
        return WriteAsync(owner, edit, async next =>
        {
            var settings = Settings(owner);
            var prior = await settings.SingleOrDefaultAsync(x => x.RequestId == edit.RequestId, token);
            if (prior is not null)
                return Replay(prior.Version, prior.Record == value.Record && prior.Version == next &&
                    prior.Setting == value.Setting && prior.Excluded == value.Excluded &&
                    prior.Roles.SequenceEqual(roles) && prior.Projects.SequenceEqual(projects));
            var version = await settings.Where(x => x.Record == value.Record).MaxAsync(x => (int?)x.Version, token) ?? 0;
            if (version != edit.ExpectedVersion) return new(null, "VERSION_MISMATCH");
            var ids = roles.Concat(projects).Append(value.Record).ToArray();
            var kinds = await Records(owner).Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Kind, token);
            if (kinds.Count != ids.Length || roles.Any(id => kinds[id] != RecordKind.Employment) ||
                projects.Any(id => kinds[id] != RecordKind.Project)) return new(null, "INVALID_LINK");
            var kind = kinds[value.Record];
            if (roles.Length > 0 && kind is not (RecordKind.Project or RecordKind.Contribution or RecordKind.Achievement) ||
                projects.Length > 0 && kind is not (RecordKind.Contribution or RecordKind.Achievement))
                return new(null, "INVALID_LINK");
            db.Add(new EvidenceVersion(owner.Workspace, value.Record, next, edit.RequestId, clock.GetUtcNow(),
                value.Setting, roles, projects, value.Excluded));
            return new(next, null);
        }, token);
    }

    private IQueryable<VocabularyVersion> Versions(Owner owner) =>
        db.Set<VocabularyVersion>().AsNoTracking().Where(x => x.WorkspaceId == owner.Workspace);

    private async Task<int> CurrentAsync(Owner owner, CancellationToken token) =>
        await Versions(owner).MaxAsync(x => (int?)x.Version, token) ?? 0;

    private async Task<Vocabulary> SnapshotAsync(Owner owner, int version, CancellationToken token)
    {
        if (version == 0) return Vocabulary.Empty;
        var terms = await db.Set<TagTerm>().AsNoTracking().Where(x => x.WorkspaceId == owner.Workspace && x.Version == version)
            .OrderBy(x => x.Id).Select(x => new Term(x.Id, x.Name, x.Aliases)).ToArrayAsync(token);
        var links = await db.Set<TagLink>().AsNoTracking().Where(x => x.WorkspaceId == owner.Workspace && x.Version == version)
            .OrderBy(x => x.Record).ThenBy(x => x.Term).Select(x => new RecordTag(x.Record, x.Term, x.Approval)).ToArrayAsync(token);
        return new(terms, links);
    }

    public Task<Revision<Vocabulary>?> VocabularyAsync(Owner owner, CancellationToken token) =>
        ReadAsync<Revision<Vocabulary>>(owner, async () =>
        {
            var version = await CurrentAsync(owner, token);
            return new(version, await SnapshotAsync(owner, version, token));
        }, token);

    private async Task<Vocabulary?> ResolveAsync(Owner owner, int version, Vocabulary? proposed, CancellationToken token)
    {
        if (proposed is null) return version == 0 ? null : await SnapshotAsync(owner, version - 1, token);
        if (!proposed.Valid()) return null;
        // Copy caller-owned arrays before awaiting the workspace lookup.
        proposed = new Vocabulary(proposed.Terms.Select(t => t with { Aliases = [.. t.Aliases] }).ToArray(),
            [.. proposed.Tags]);
        var ids = proposed.Tags.Select(x => x.Record).Distinct().ToArray();
        return await OwnedAsync(owner, ids, token) ? proposed : null;
    }

    public Task<VocabularyPreview?> PreviewAsync(Owner owner, Vocabulary proposed, CancellationToken token) =>
        proposed is null ? Task.FromResult<VocabularyPreview?>(null) : PreviewChangeAsync(owner, proposed, token);

    public Task<VocabularyPreview?> PreviewUndoAsync(Owner owner, CancellationToken token) =>
        PreviewChangeAsync(owner, null, token);

    private Task<VocabularyPreview?> PreviewChangeAsync(Owner owner, Vocabulary? proposed, CancellationToken token) =>
        ReadAsync<VocabularyPreview>(owner, async () =>
        {
            var version = await CurrentAsync(owner, token);
            var next = await ResolveAsync(owner, version, proposed, token);
            if (next is null) return null;
            var current = await SnapshotAsync(owner, version, token);
            return new(version, current.Affected(next));
        }, token);

    public Task<WriteResult> ApplyAsync(Owner owner, Edit<Vocabulary> edit, CancellationToken token) =>
        edit.Value is null ? Task.FromResult(new WriteResult(null, "INVALID_VOCABULARY")) :
            ChangeAsync(owner, new(edit.RequestId, edit.ExpectedVersion, edit.Value), token);

    public Task<WriteResult> UndoAsync(Owner owner, Guid requestId, int expectedVersion, CancellationToken token) =>
        ChangeAsync(owner, new(requestId, expectedVersion, null), token);

    private Task<WriteResult> ChangeAsync(Owner owner, Edit<Vocabulary?> edit, CancellationToken token) =>
        WriteAsync(owner, edit, async next =>
        {
            var prior = await Versions(owner).SingleOrDefaultAsync(x => x.RequestId == edit.RequestId, token);
            if (prior is not null)
            {
                if (prior.Version != next || prior.Undo != (edit.Value is null)) return Replay(next, false);
                if (edit.Value is null) return Replay(next, true);
                var saved = await SnapshotAsync(owner, next, token);
                return Replay(next, edit.Value.Valid() && saved.Equivalent(edit.Value));
            }
            var version = await CurrentAsync(owner, token);
            if (version != edit.ExpectedVersion) return new(null, "VERSION_MISMATCH");
            var proposal = await ResolveAsync(owner, version, edit.Value, token);
            if (proposal is null) return new(null, "INVALID_VOCABULARY");
            db.Add(new VocabularyVersion(owner.Workspace, next, edit.RequestId, clock.GetUtcNow(), edit.Value is null));
            db.AddRange(proposal.Terms.Select(t => new TagTerm(owner.Workspace, next, t.Id, t.Name, t.Aliases)));
            db.AddRange(proposal.Tags.Select(t => new TagLink(owner.Workspace, next, t.Term, t.Record, t.Approval)));
            return new(next, null);
        }, token);
}
