using System.Text.Json;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Resumes;
using TailorFolio.Persistence.Designs;
using TailorFolio.Persistence.Operations;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore
{
    private sealed record RestoreCopy(int DraftVersion, RevisionRestoration Restoration, DraftDesignRow Stored,
        DraftDesignDocument Document);

    public async Task<RevisionRestorePreview?> PreviewRestoreAsync(Owner owner, Guid draft, Guid revision,
        PreviewRevisionRestore request, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var (_, preview) = await PrepareRestoreAsync(owner, draft, revision, request.UpgradeComponents, request.Repairs, token);
        return preview.Issue?.Code == "NOT_FOUND" ? null : preview;
    }

    public async Task<DraftResult> RestoreAsync(Owner owner, Guid id, Guid revision, RestoreRevision request, CancellationToken token)
    {
        if (id == Guid.Empty || revision == Guid.Empty || request.RequestId == Guid.Empty || !Text(request.Title, MaxTitleLength))
            return new(null, "INVALID_DRAFT");

        return await WriteAsync(owner, request.RequestId, new { Draft = id, Revision = revision, Restore = request }, async (fingerprint, ct) =>
        {
            var (copy, preview) = await PrepareRestoreAsync(owner, id, revision, request.UpgradeComponents, request.Repairs, ct);
            if (copy is null) return new(null, preview.Issue?.Code ?? "INVALID_DESIGN");
            var restoration = copy.Restoration;
            var draft = new DraftRow(owner.Workspace, request.RequestId, 1, request.Title, restoration.Application,
                restoration.ApplicationVersion, id, copy.DraftVersion, clock.GetUtcNow(), fingerprint)
            {
                StartingRevision = revision,
                DesignVersion = 1,
                Pinned = restoration.Preferences.Pinned,
                Preferred = restoration.Preferences.Preferred,
                Excluded = restoration.Preferences.Excluded
            };
            var items = restoration.Fields.Select(field => field.Item).Distinct().ToDictionary(item => item, _ => Guid.NewGuid());
            db.Add(draft);
            db.AddRange(restoration.Fields.Select(row => row with { DraftId = draft.Id, Item = items[row.Item] }));
            await CopyDesignVersionAsync(owner, copy.Stored, draft, items, copy.Document, ct);
            return Saved(draft);
        }, token);
    }

    private async Task<(RestoreCopy? Copy, RevisionRestorePreview Preview)> PrepareRestoreAsync(Owner owner, Guid id, Guid revision,
        bool upgrade, RevisionComponentRepair[]? repairs, CancellationToken token)
    {
        var saved = await Revisions(owner).Where(row => row.DraftId == id && row.Id == revision)
            .Select(row => new { row.DraftVersion, row.DesignVersion, row.Restoration }).SingleOrDefaultAsync(token);
        if (saved is null) return BlockRestore("NOT_FOUND", "Choose a revision in this workspace.");
        var restoration = JsonSerializer.Deserialize<RevisionRestoration>(saved.Restoration, RevisionJson);
        if (restoration is not { FormatVersion: RestorationFormat })
            return BlockRestore("REVISION_FORMAT_UNSUPPORTED", "Open the approved output while a reader for this revision is restored.");

        var sources = restoration.Fields.Where(row => row.SourceRecord.HasValue).ToArray();
        var records = sources.Select(row => row.SourceRecord.GetValueOrDefault()).Distinct().ToArray();
        var current = await EligibleFields(LatestVersions(owner, records)).Select(row => new { row.Id, row.Key }).ToArrayAsync(token);
        var eligible = current.Select(row => (row.Id, row.Key)).ToHashSet();
        if (sources.Any(row => !eligible.Contains((row.SourceRecord.GetValueOrDefault(), row.Key))))
            return BlockRestore("SOURCE_UNAVAILABLE", "Review the current source permissions before restoring this revision.");

        var stored = await Designs(owner, id).SingleAsync(row => row.Version == saved.DesignVersion, token);
        var original = WithReviewPaper(ReadDocument(stored), restoration.Paper);
        var draftId = new DraftId(owner.Workspace.ToString(), id.ToString());
        if (original.ToTree(draftId) is not { } originalTree)
            return BlockRestore("INVALID_DESIGN", "Open the approved output while the historical design is repaired.");

        var replacements = new Dictionary<string, int>(StringComparer.Ordinal);
        if (repairs is not null && (repairs.Length > original.Nodes.Length || repairs.Any(repair =>
            repair is null || string.IsNullOrWhiteSpace(repair.Node) || repair.Version <= 0 ||
            !originalTree.Nodes.ContainsKey(new(draftId, repair.Node)) || !replacements.TryAdd(repair.Node, repair.Version))))
            return BlockRestore("INVALID_COMPONENT_REPAIR", "Choose one supported version for each affected node.");

        var entries = original.Nodes.Select(entry => replacements.TryGetValue(entry.Id, out var version)
            ? entry with { ComponentVersion = version } : entry).ToArray();
        var document = replacements.Count == 0 ? original : original with { Nodes = entries };
        var tree = replacements.Count == 0 ? originalTree : document.ToTree(draftId);
        if (tree is null)
            return BlockRestore("INVALID_DESIGN", "Repair the historical design before restoring it.");
        var fields = restoration.Fields.Select(field => new DesignField(field.Item, field.Key, field.SourceRecord)).ToArray();
        var (inputs, _) = await DesignInputsAsync(owner, id, tree, token, restoredFields: fields);
        if (DesignResolver.Resolve(tree, inputs).Issue is { } issue) return BlockRestore(issue, tree);

        var changes = original.Nodes.Zip(entries).Where(pair => pair.First.ComponentVersion != pair.Second.ComponentVersion)
            .Select(pair => new ComponentUpgrade(pair.First.Id, new(pair.First.Component, pair.First.ComponentVersion),
                new(pair.Second.Component, pair.Second.ComponentVersion), null)).ToArray();
        if (upgrade)
        {
            var migration = ProjectLinkMigration.Apply(tree, inputs);
            if (migration.Changes.Length > 0)
            {
                if (DesignResolver.Resolve(migration.Tree, inputs).Issue is { } failure) return BlockRestore(failure, migration.Tree);
                document = PortableDocument(migration.Tree, document.Captions) with { Template = document.Template };
                changes = [.. changes, .. migration.Changes];
            }
        }

        return (new(saved.DraftVersion, restoration, stored, document), new(changes, null));
    }

    private static (RestoreCopy?, RevisionRestorePreview) BlockRestore(string code, string message) =>
        (null, new([], new(code, message)));

    private static (RestoreCopy?, RevisionRestorePreview) BlockRestore(DesignIssue issue, DesignTree tree)
    {
        var component = issue.Node is { } node ? tree.Nodes.GetValueOrDefault(node)?.Component : null;
        return (null, new([], new(issue.Code, issue.Message, issue.Node?.Value, component)));
    }
}
