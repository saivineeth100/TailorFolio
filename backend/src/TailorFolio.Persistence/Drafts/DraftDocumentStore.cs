using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;
using TailorFolio.ResumeEngine.Designs;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore : IDraftDocuments
{
    public async Task<DraftCover?> CoverAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var draft = await Drafts(owner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (draft is null) return null;
        var draftId = new DraftId(owner.Workspace.ToString(), id.ToString());

        DocumentSnapshot? snapshot;
        string? layout = null;
        if (draft.DesignVersion is { } version)
        {
            var document = ReadDocument(await Designs(owner, id).SingleAsync(row => row.Version == version, token));
            snapshot = document.ToTree(draftId) is { } tree ? await LoadDocumentAsync(owner, id, document, tree, token) : null;
            if (document.Template is { } template)
                layout = TemplatePresets.All.FirstOrDefault(preset => preset.Id == template.Id && preset.Version == template.Version)?.Name
                    ?? (await FindTemplateAssetAsync(owner, template, token))?.Name;
        }
        else
        {
            var blank = InitialDesign(draftId, [], new()).ToTree(draftId)!;
            var (inputs, wording) = await DesignInputsAsync(owner, id, blank, token, includePreviouslySelected: true);
            var ordered = await OrderedDraftItemsAsync(owner, id, token);
            var design = InitialDesign(draftId, ordered, inputs).ToTree(draftId);
            var fields = await ReadDocumentFieldsAsync(owner, id, draftId, wording, token);
            snapshot = design is null ? null : new(design, inputs, [.. fields]);
        }

        var content = snapshot is null ? null : DocumentResolver.ResolveOwner(snapshot);
        return new(draft.Version, layout, content is null ? null : content with { Destinations = [] });
    }

    public async Task<DraftDocumentPreview?> PreviewAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var draft = await Drafts(owner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (draft?.DesignVersion is not { } version) return null;

        // Profile, wording and design writes take the same owner lock. Read these versions together.
        var stored = await Designs(owner, id).SingleAsync(row => row.Version == version, token);
        var document = ReadDocument(stored);
        var draftId = new DraftId(owner.Workspace.ToString(), id.ToString());
        var reference = new DraftDesignVersion(id, draft.Version, version);
        if (document.ToTree(draftId) is not { } tree)
            return new(reference, new(null, new("INVALID_DESIGN", "Repair the stored document structure.")));

        return new(reference, await ResolveDocumentAsync(owner, id, document, tree, token));
    }

    private async Task<PreviewResult> ResolveDocumentAsync(Owner owner, Guid id, DraftDesignDocument document, DesignTree tree,
        CancellationToken token) => DocumentResolver.Preview(await LoadDocumentAsync(owner, id, document, tree, token));

    private async Task<DocumentSnapshot> LoadDocumentAsync(Owner owner, Guid id, DraftDesignDocument document, DesignTree tree,
        CancellationToken token)
    {
        // An accepted structural binding can outlive current visibility. Resolve the remaining content without
        // fetching or rendering the newly restricted value.
        var (design, wording) = await DesignInputsAsync(owner, id, tree, token, includePreviouslySelected: true);
        var fields = await ReadDocumentFieldsAsync(owner, id, tree.Draft, wording, token);
        return new DocumentSnapshot(tree, design, [.. fields])
        {
            Captions = [.. document.Captions.Select(caption => new DocumentCaption(new(tree.Draft, caption.Placement),
                new(caption.Field), caption.Text, caption.Hidden, caption.Locked))]
        };
    }

    private async Task<DocumentField[]> ReadDocumentFieldsAsync(Owner owner, Guid id, DraftId draft,
        HashSet<(DraftItemId Item, string Field)> wording, CancellationToken token)
    {
        var selected = Fields(owner, id);
        var metadata = await selected.OrderBy(row => row.Position)
            .Select(row => new { row.Item, row.Key, row.Hidden, row.Locked, row.SourceRecord, row.SourceVersion })
            .ToArrayAsync(token);
        var sources = metadata.Where(row => row.SourceRecord.HasValue).Select(row => row.SourceRecord.GetValueOrDefault())
            .Distinct().ToArray();
        var versions = db.Set<ProfileVersion>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace);

        var eligible = EligibleFields(LatestVersions(owner, sources));
        var acceptedFields = db.Set<FieldRow>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace &&
            row.Visibility == Visibility.Eligible);
        // Project wording only after both the accepted field and its latest policy permit disclosure.
        var bound = from row in selected
                    where !row.Hidden && row.Key != "context"
                    join current in eligible on new { row.WorkspaceId, Id = row.SourceRecord, row.Key }
                        equals new { current.WorkspaceId, Id = (Guid?)current.Id, current.Key }
                    join accepted in acceptedFields on new { row.WorkspaceId, Id = row.SourceRecord, Version = row.SourceVersion, row.Key }
                        equals new { accepted.WorkspaceId, Id = (Guid?)accepted.Id, Version = (int?)accepted.Version, accepted.Key }
                    join record in db.Set<ProfileRecord>() on new { current.WorkspaceId, current.Id }
                        equals new { record.WorkspaceId, record.Id }
                    select new
                    {
                        row.Item,
                        row.Key,
                        row.Replacement,
                        Accepted = accepted.Value,
                        Current = current.Value,
                        accepted.Label,
                        CurrentLabel = current.Label,
                        Manual = accepted.ManualOnly || current.ManualOnly ||
                            versions.Any(v => v.Id == record.Id && v.ManualOnly &&
                                (v.Version == accepted.Version || v.Version == current.Version)) ||
                            versions.Any(v => v.Id == record.ParentId && v.ManualOnly &&
                                !versions.Any(next => next.Id == v.Id && next.Version > v.Version))
                    };
        var values = await bound.ToDictionaryAsync(row => (row.Item, row.Key), token);
        var originals = await selected.Where(row => !row.Hidden && row.SourceRecord == null)
            .Select(row => new { row.Item, row.Key, Text = row.Replacement ?? row.OriginalText })
            .ToDictionaryAsync(row => (row.Item, row.Key), row => row.Text, token);

        return [.. metadata.Select(row =>
        {
            var item = new DraftItemId(draft, row.Item.ToString());
            var target = new DraftFieldId(item, new(row.Key));
            if (row.SourceRecord is not { } source)
                return new DocumentField(target, originals.GetValueOrDefault((row.Item, row.Key))) { Hidden = row.Hidden, Locked = row.Locked };
            var value = values.GetValueOrDefault((row.Item, row.Key));
            var canEdit = wording.Contains((item, row.Key));
            return new DocumentField(target, canEdit ? value?.Replacement ?? value?.Accepted : value?.Accepted)
            {
                Binding = new(target, new(draft.Workspace, source.ToString()), row.SourceVersion.GetValueOrDefault()),
                Label = value?.Label,
                Hidden = row.Hidden,
                Locked = row.Locked,
                ManualOnly = value?.Manual == true,
                AllowsCaption = canEdit,
                SourceChanged = value is not null && (value.Accepted != value.Current || value.Label != value.CurrentLabel)
            };
        })];
    }
}
