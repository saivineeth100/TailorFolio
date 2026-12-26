using TailorFolio.Application.Drafts;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Matching;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Matching;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Identity;

public sealed partial class GrantStore : IEvidenceSearch
{
    public Task<SearchResult?> SearchDraftAsync(Owner owner, Guid draft, SearchRequest request, CancellationToken token) =>
        SearchAsync(owner, null, null, draft, request, token);

    public Task<SearchResult?> SearchAsync(Owner owner, Guid application, SearchRequest request, CancellationToken token) =>
        SearchAsync(owner, null, application, null, request, token);

    public Task<SearchResult?> SearchAsync(Delegation caller, Guid application, SearchRequest request, CancellationToken token) =>
        SearchAsync(caller.Owner, caller, application, null, request, token);

    private async Task<SearchResult?> SearchAsync(Owner owner, Delegation? caller, Guid? application, Guid? draft,
        SearchRequest request, CancellationToken token)
    {
        var filters = request.Filters ?? new();
        if (!filters.Valid() || request.Criteria is null) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        Permission[]? permissions = null;
        if (caller is null)
        {
            if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        }
        else
        {
            var grant = await LiveAsync(caller, token);
            if (grant is null || !caller.Scopes.Contains("evidence.search")) return null;
            permissions = Describe(grant).Consent.Permissions.Where(p =>
                p.Action == "search_evidence" && p.Application == application && p.Valid()).ToArray();
            if (permissions.Length == 0) return null;
        }

        var workspace = owner.Workspace;
        DraftPreferences? preferences = null;
        if (draft is { } resume)
        {
            var target = await db.Set<DraftRow>().Where(d => d.WorkspaceId == workspace && d.Id == resume)
                .Select(d => new { d.Application, d.Pinned, d.Preferred, d.Excluded }).SingleOrDefaultAsync(token);
            if (target?.Application is not Guid jobId) return null;
            application = jobId;
            preferences = new(target.Pinned, target.Preferred, target.Excluded);
        }

        if (application is not Guid applicationId) return null;
        var job = await db.Set<JobVersion>().Where(j => j.WorkspaceId == workspace && j.Id == application)
            .OrderByDescending(j => j.Version).Select(j => new { j.Date, j.Version, j.ExcludedRecords }).FirstOrDefaultAsync(token);
        if (job == null || job.Version != request.DescriptionVersion) return null;
        var criteria = InterpretRequirements.Manual(request.Criteria);
        if (criteria is null) return null;
        var review = new RequirementReview(applicationId, job.Version, job.Date, criteria);

        var fields = Eligible(workspace).Where(x => !job.ExcludedRecords.Contains(x.Record.Id));
        if (preferences is { Excluded.Length: > 0 })
            fields = fields.Where(x => !preferences.Excluded.Contains(x.Record.Id));
        if (permissions != null)
        {
            // Match exact pairs in SQL. Independent record and key lists would widen consent.
            var keys = permissions.Select(p => p.Resource + "/" + p.Field).ToArray();
            fields = fields.Where(x => keys.Contains(x.Record.Id.ToString() + "/" + x.Field.Key));
        }
        var rows = await fields.Select(x => new { x.Record.Id, x.Record.Kind, x.Field.Key, x.Field.Value }).ToListAsync(token);
        var ids = rows.Select(f => f.Id).Distinct().ToArray();
        // A field grant does not implicitly expose private matching metadata.
        Guid[] Authorized(string key) => permissions == null ? ids :
            permissions.Where(p => p.Field == key).Select(p => p.Resource!.Value).Intersect(ids).ToArray();
        var settingIds = Authorized("setting");
        var tagIds = Authorized("tags");
        var settings = db.Set<EvidenceVersion>().Where(e => e.WorkspaceId == workspace);
        var current = await settings.Where(e => settingIds.Contains(e.Record) &&
            !settings.Any(n => n.Record == e.Record && n.Version > e.Version))
            .Select(e => new { e.Record, e.Setting }).ToDictionaryAsync(e => e.Record, e => e.Setting, token);
        var tagged = tagIds.ToHashSet();
        var records = rows.GroupBy(f => f.Id).Select(group => new SearchRecord(group.Key, group.First().Kind,
            current.GetValueOrDefault(group.Key), group.ToDictionary(f => f.Key, f => f.Value), tagged.Contains(group.Key)));
        var vocabulary = await SearchVocabularyAsync(workspace, tagIds, token);
        var assessments = Ranking.Evaluate(review, records, vocabulary, filters, token, preferences);
        if (caller != null && await LiveAsync(caller, token) is null) return null;
        return new(applicationId, job.Version, job.Date, assessments);
    }

    private async Task<Vocabulary> SearchVocabularyAsync(Guid workspace, Guid[] ids, CancellationToken token)
    {
        if (ids.Length == 0) return Vocabulary.Empty;
        var version = await db.Set<VocabularyVersion>().Where(v => v.WorkspaceId == workspace)
            .MaxAsync(v => (int?)v.Version, token);
        if (version is null) return Vocabulary.Empty;
        var terms = await db.Set<TagTerm>().Where(t => t.WorkspaceId == workspace && t.Version == version)
            .Select(t => new Term(t.Id, t.Name, t.Aliases)).ToArrayAsync(token);
        var tags = await db.Set<TagLink>().Where(t => t.WorkspaceId == workspace && t.Version == version && ids.Contains(t.Record))
            .Select(t => new RecordTag(t.Record, t.Term, t.Approval)).ToArrayAsync(token);
        return new(terms, tags);
    }
}
