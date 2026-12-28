using System.Security.Cryptography;
using System.Text.Json;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Matching;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Drafts;

/// <summary>Draft creation and its retry receipt commit together under the owner lock.</summary>
public sealed partial class DraftStore(AccountContext db, TimeProvider clock) : IDrafts
{
    private const int MaxTitleLength = 160;
    internal const int MaxFields = 500;
    private const int MaxKeyLength = 80;
    private const int MaxTextLength = 16000;

    private IQueryable<DraftRow> Drafts(Owner owner) =>
        db.Set<DraftRow>().AsNoTracking().Where(d => d.WorkspaceId == owner.Workspace);

    private IQueryable<DraftFieldRow> Fields(Owner owner, Guid draft) =>
        db.Set<DraftFieldRow>().AsNoTracking().Where(f => f.WorkspaceId == owner.Workspace && f.DraftId == draft);

    private static bool Text(string? value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= limit && !value.Contains('\0');

    internal static bool Valid(CreateDraft request) =>
        request.RequestId != Guid.Empty && Text(request.Title, MaxTitleLength) && request.Application != Guid.Empty &&
        (request.ExpectedApplicationVersion is null || request.Application.HasValue && request.ExpectedApplicationVersion > 0) &&
        request.Selections is { Length: <= MaxFields } && request.OriginalText is { Length: <= MaxFields } &&
        request.OriginalText.All(text => Text(text, MaxTextLength)) &&
        request.Selections.All(selection => selection is { Record: var id, Version: > 0, Fields.Length: > 0 and <= MaxFields } &&
            id != Guid.Empty && selection.Fields.All(key => Text(key, MaxKeyLength)) &&
            selection.Fields.Distinct(StringComparer.Ordinal).Count() == selection.Fields.Length) &&
        request.Selections.Select(selection => selection.Record).Distinct().Count() == request.Selections.Length &&
        request.Selections.Sum(selection => selection.Fields.Length) + request.OriginalText.Length <= MaxFields;

    public Task<DraftResult> CreateAsync(Owner owner, CreateDraft request, CancellationToken token)
    {
        if (!Valid(request)) return Task.FromResult(new DraftResult(null, "INVALID_DRAFT"));
        return WriteAsync(owner, request.RequestId, new { Create = request }, (fingerprint, ct) =>
            StageCreateAsync(owner, request.RequestId, request, fingerprint, ct), token);
    }

    // Both adapters validate consent before staging, inside the transaction that saves the draft.
    internal async Task<DraftResult> StageCreateAsync(Owner owner, Guid id, CreateDraft request, string fingerprint,
        CancellationToken token)
    {
        int? applicationVersion = null;
        if (request.Application is { } application)
        {
            applicationVersion = await db.Set<JobVersion>().Where(j => j.WorkspaceId == owner.Workspace && j.Id == application)
                .MaxAsync(j => (int?)j.Version, token);
            if (applicationVersion is null) return new(null, "NOT_FOUND");
            if (request.ExpectedApplicationVersion is { } expected && applicationVersion != expected)
                return new(null, "VERSION_MISMATCH");
        }

        var error = await ValidateSourcesAsync(owner, request.Selections, token);
        if (error != null) return new(null, error);
        var draft = new DraftRow(owner.Workspace, id, 1, request.Title, request.Application,
            applicationVersion, null, null, clock.GetUtcNow(), fingerprint);
        db.Add(draft);
        db.AddRange(CreateFields(draft, request));
        return Saved(draft);
    }

    private IQueryable<ProfileVersion> LatestVersions(Owner owner, Guid[] ids)
    {
        var versions = db.Set<ProfileVersion>().Where(v => v.WorkspaceId == owner.Workspace && ids.Contains(v.Id));
        return versions.Where(v => !versions.Any(n => n.Id == v.Id && n.Version > v.Version));
    }

    // Pick the latest revision before filtering so a hidden or removed field cannot fall back to an older value.
    private IQueryable<FieldRow> EligibleFields(IQueryable<ProfileVersion> latest) =>
        from version in latest
        join field in db.Set<FieldRow>() on new { version.WorkspaceId, version.Id, version.Version }
            equals new { field.WorkspaceId, field.Id, field.Version }
        where field.Visibility == Visibility.Eligible && field.Key != "notes" && field.Key != "evidence"
        select field;

    private async Task<string?> ValidateSourcesAsync(Owner owner, DraftSelection[] selections, CancellationToken token)
    {
        if (selections.Length == 0) return null;
        var ids = selections.Select(s => s.Record).ToArray();
        var latest = LatestVersions(owner, ids);
        var current = await latest.Select(v => new { v.Id, v.Version }).ToDictionaryAsync(v => v.Id, v => v.Version, token);
        if (current.Count != selections.Length) return "SOURCE_UNAVAILABLE";
        if (selections.Any(s => s.Version != current[s.Record])) return "VERSION_MISMATCH";

        var eligible = await EligibleFields(latest).Select(f => new { f.Id, f.Key }).ToArrayAsync(token);
        var keys = eligible.Select(f => (f.Id, f.Key)).ToHashSet();
        return selections.Any(s => s.Fields.Any(key => !keys.Contains((s.Record, key)))) ? "SOURCE_UNAVAILABLE" : null;
    }

    private static IEnumerable<DraftFieldRow> CreateFields(DraftRow draft, CreateDraft request)
    {
        var position = 0;
        foreach (var selection in request.Selections)
        {
            var item = Guid.NewGuid();
            foreach (var key in selection.Fields)
                yield return new(draft.WorkspaceId, draft.Id, item, key, position++, item, selection.Record, selection.Version, null);
        }
        foreach (var text in request.OriginalText)
        {
            var item = Guid.NewGuid();
            yield return new(draft.WorkspaceId, draft.Id, item, "text", position++, item, null, null, text);
        }
    }

    internal static bool ValidFork(Guid parent, ForkDraft request) =>
        parent != Guid.Empty && request.RequestId != Guid.Empty && request.ExpectedVersion > 0 &&
        Text(request.Title, MaxTitleLength);

    public Task<DraftResult> ForkAsync(Owner owner, Guid parent, ForkDraft request, CancellationToken token)
    {
        if (!ValidFork(parent, request)) return Task.FromResult(new DraftResult(null, "INVALID_DRAFT"));
        return WriteAsync(owner, request.RequestId, new { Parent = parent, Fork = request }, (fingerprint, ct) =>
            StageForkAsync(owner, parent, request.RequestId, request, fingerprint, ct), token);
    }

    internal async Task<DraftResult> StageForkAsync(Owner owner, Guid parent, Guid id, ForkDraft request,
        string fingerprint, CancellationToken token)
    {
        var source = await Drafts(owner).SingleOrDefaultAsync(d => d.Id == parent, token);
        if (source is null) return new(null, "NOT_FOUND");
        if (source.Version != request.ExpectedVersion) return new(null, "VERSION_MISMATCH");
        var draft = new DraftRow(owner.Workspace, id, 1, request.Title, source.Application,
            source.ApplicationVersion, source.Id, source.Version, clock.GetUtcNow(), fingerprint)
        {
            Pinned = source.Pinned,
            Preferred = source.Preferred,
            Excluded = source.Excluded,
            DesignVersion = source.DesignVersion is null ? null : 1
        };
        var fields = await Fields(owner, source.Id).ToListAsync(token);
        var items = fields.Select(f => f.Item).Distinct().ToDictionary(item => item, _ => Guid.NewGuid());
        db.Add(draft);
        db.AddRange(fields.Select(f => f with { DraftId = draft.Id, Item = items[f.Item] }));
        await CopyDesignAsync(owner, source, draft, items, token);
        return Saved(draft);
    }

    private async Task<DraftResult> WriteAsync<T>(Owner owner, Guid id, T request,
        Func<string, CancellationToken, Task<DraftResult>> write, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");
        var fingerprint = Fingerprint(request);
        var prior = await Drafts(owner).SingleOrDefaultAsync(d => d.Id == id, token);
        if (prior != null) return prior.RequestFingerprint == fingerprint ? new(new(prior.Id, 1), null) : new(null, "KEY_REUSED");
        var result = await write(fingerprint, token);
        if (result.Error != null) return result;
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return result;
    }

    internal static string Fingerprint<T>(T request) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));

    private static DraftResult Saved(DraftRow row) => new(new(row.Id, row.Version), null);
    private static DraftSummary Summary(DraftRow row) => new(row.Id, row.Version, row.Title, row.Application,
        row.ApplicationVersion, row.Parent, row.ParentVersion, row.Created);

    public async Task<IReadOnlyList<DraftSummary>?> ListAsync(Owner owner, Guid? after, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var drafts = Drafts(owner);
        if (after is { } cursor) drafts = drafts.Where(d => d.Id.CompareTo(cursor) > 0);
        return await drafts.OrderBy(d => d.Id).Take(IDrafts.PageSize)
            .Select(d => new DraftSummary(d.Id, d.Version, d.Title, d.Application, d.ApplicationVersion,
                d.Parent, d.ParentVersion, d.Created)).ToListAsync(token);
    }

    private async Task<(DraftField Field, Guid Origin, Guid? Record)[]> ReadFieldsAsync(Owner owner, Guid id, CancellationToken token)
    {
        var master = db.Set<FieldRow>();
        var rows = await Fields(owner, id).OrderBy(f => f.Position)
            .Select(f => new
            {
                f.Item,
                f.Key,
                f.Origin,
                f.SourceRecord,
                f.SourceVersion,
                f.Replacement,
                f.Hidden,
                f.Locked,
                f.OriginalText,
                Accepted = master.Where(m => m.WorkspaceId == f.WorkspaceId && m.Id == f.SourceRecord &&
                    m.Version == f.SourceVersion && m.Key == f.Key).Select(m => new { m.Value, m.Label }).FirstOrDefault()
            }).ToArrayAsync(token);
        var latest = await LatestFieldsAsync(owner, rows.Where(f => f.SourceRecord.HasValue)
            .Select(f => f.SourceRecord!.Value).Distinct().ToArray(), token);
        var draft = new DraftId(owner.Workspace.ToString(), id.ToString());
        return rows.Select(row =>
        {
            var target = new DraftFieldId(new(draft, row.Item.ToString()), new(row.Key));
            var text = row.OriginalText ?? row.Accepted?.Value ?? throw new InvalidOperationException("Draft content unavailable.");
            var source = row.SourceRecord is { } record && row.SourceVersion is { } version
                ? new FieldBinding(target, new(draft.Workspace, record.ToString()), version).Source
                : null;
            var current = row.SourceRecord is Guid id && latest.TryGetValue((id, row.Key), out var field) ? field : null;
            var review = current != null && (current.Value != text || current.Label != row.Accepted?.Label)
                ? new SourceReview(current.Version, current.Value)
                : null;
            // Retain earlier wording for owner review if a field has since become a protected fact.
            var canUseWording = source is null || current is { AllowsWording: true };
            var effective = canUseWording ? row.Replacement ?? text : text;
            return (new DraftField(target, source, effective, row.Replacement, row.Hidden, row.Locked,
                review, source != null && current is null, text, canUseWording), row.Origin, row.SourceRecord);
        }).ToArray();
    }

    public async Task<DraftSnapshot?> ReadAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var draft = await Drafts(owner).SingleOrDefaultAsync(d => d.Id == id, token);
        if (draft is null) return null;
        var fields = await ReadFieldsAsync(owner, id, token);
        return new(Summary(draft), fields.Select(row => row.Field).ToArray(), Preferences(draft));
    }

    private static DraftPreferences Preferences(DraftRow draft) => new(draft.Pinned, draft.Preferred, draft.Excluded);

    public async Task<DraftComparison?> CompareAsync(Owner owner, Guid left, Guid right, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var drafts = await Drafts(owner).Where(d => d.Id == left || d.Id == right).ToDictionaryAsync(d => d.Id, token);
        if (!drafts.TryGetValue(left, out var first) || !drafts.TryGetValue(right, out var second)) return null;
        if (left == right) return new(Summary(first), Summary(second), [], Preferences(first), Preferences(second));
        var before = await ReadFieldsAsync(owner, left, token);
        var after = await ReadFieldsAsync(owner, right, token);

        // Match master fields by their stable source identity and original wording by its fork lineage.
        static (Guid? Record, Guid? Origin, FieldKey Key) Key((DraftField Field, Guid Origin, Guid? Record) row) =>
            (row.Record, row.Record is null ? row.Origin : null, row.Field.Target.Key);
        var previous = before.ToDictionary(Key, row => row.Field);
        var current = after.ToDictionary(Key, row => row.Field);
        var differences = new List<DraftDifference>();
        foreach (var key in previous.Keys.Union(current.Keys))
        {
            var oldField = previous.GetValueOrDefault(key);
            var newField = current.GetValueOrDefault(key);
            if (oldField?.Source != newField?.Source || oldField?.Text != newField?.Text ||
                oldField?.Replacement != newField?.Replacement || oldField?.Hidden != newField?.Hidden ||
                oldField?.Locked != newField?.Locked)
                differences.Add(new(oldField, newField));
        }
        return new(Summary(first), Summary(second), differences.ToArray(), Preferences(first), Preferences(second));
    }
}
