using System.Collections.Immutable;
using System.Text.Json;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.Persistence.Designs;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;
using TailorFolio.ResumeEngine.Catalog;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore : IDraftDesigns
{
    private const string SaveDesignOperation = "save-draft-design";
    private static readonly JsonSerializerOptions DesignJson = new(JsonSerializerDefaults.Web)
    {
        // PostgreSQL jsonb may put a style value's properties before its type discriminator.
        AllowOutOfOrderMetadataProperties = true
    };

    public async Task<DraftDesignResult> SaveDesignAsync(Owner owner, Guid id, SaveDraftDesign request, CancellationToken token)
    {
        if (id == Guid.Empty || request.RequestId == Guid.Empty || request.ExpectedVersion is <= 0 or int.MaxValue ||
            request.Design?.ToTree(new(owner.Workspace.ToString(), id.ToString())) is not { } tree)
            return new(null, "INVALID_DESIGN");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, draft: id)) return new(null, "NOT_FOUND");

        var fingerprint = DesignFingerprint.Create(new { id, request });
        var prior = await db.FindReceiptAsync(owner, SaveDesignOperation, request.RequestId, token);
        if (prior is not null)
        {
            if (prior.Fingerprint != fingerprint) return new(null, "KEY_REUSED");
            var saved = await Designs(owner, id).SingleAsync(row => row.SavedDraftVersion == prior.Version, token);
            return new(Reference(saved), null);
        }

        DetachSavedDraft(owner.Workspace, id);
        var draft = await Drafts(owner).AsTracking().SingleOrDefaultAsync(d => d.Id == id, token);
        if (draft is null) return new(null, "NOT_FOUND");
        if (draft.Version != request.ExpectedVersion) return new(null, "VERSION_MISMATCH");

        var result = await StageDesignAsync(owner, draft, request.Design, tree, token);
        if (result.Saved is not { } savedDesign) return result;
        db.Receipts.Add(new(owner.Workspace, Guid.NewGuid(), owner.Actor, owner.Client, SaveDesignOperation,
            request.RequestId, fingerprint, savedDesign.DraftVersion, clock.GetUtcNow()));
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return result;
    }

    private async Task<DraftDesignResult> StageDesignAsync(Owner owner, DraftRow draft, DraftDesignDocument candidate,
        DesignTree tree, CancellationToken token)
    {
        var id = draft.Id;
        var (inputs, wording) = await DesignInputsAsync(owner, id, tree, token);
        var resolved = DesignResolver.Resolve(tree, inputs);
        if (resolved.Design is not { Tree: var validated }) return new(null, resolved.Issue?.Code ?? "INVALID_DESIGN");

        var active = validated.ActiveOrder.ToHashSet();
        var version = (draft.DesignVersion ?? 0) + 1;
        var index = validated.Placements.Values.Select(node =>
        {
            var placed = validated.Nodes[node];
            return new DraftPlacementRow(owner.Workspace, id, version, placed.Placement!.Value, node.Value,
                Guid.Parse(placed.Item!.Value), active.Contains(node));
        }).ToArray();
        if (!ValidCaptions(candidate.Captions, index, inputs, wording, tree.Draft))
            return new(null, "INVALID_CAPTION");

        var current = draft.DesignVersion is { } oldVersion
            ? await Placements(owner, id, oldVersion).ToDictionaryAsync(row => row.Placement, row => row.Item, token)
            : [];
        if (index.Any(row => current.TryGetValue(row.Placement, out var item) && row.Item != item))
            return new(null, "PLACEMENT_REBOUND");
        if (!await AllowsArchivedPlacementsAsync(owner, draft, candidate, token))
            return new(null, "COMPONENT_ARCHIVED");

        var document = candidate with
        {
            Nodes = [.. candidate.Nodes.Select(entry => entry with
            {
                Children = [.. validated.Nodes[new(tree.Draft, entry.Id)].Children
                    .Select(edge => new DesignChild(edge.Node.Value, edge.Slot))]
            })]
        };
        var row = new DraftDesignRow(owner.Workspace, id, version, draft.Version + 1, JsonSerializer.Serialize(document, DesignJson));
        db.Add(row);
        db.AddRange(index);
        db.Entry(draft).CurrentValues.SetValues(draft with { Version = row.SavedDraftVersion, DesignVersion = version });
        return new(Reference(row), null);
    }

    public async Task<DraftDesignSnapshot?> ReadDesignAsync(Owner owner, Guid id, int? version, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return null;
        var draft = await Drafts(owner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (draft is null || (version ?? draft.DesignVersion) is not { } desired) return null;
        var stored = await Designs(owner, id).SingleOrDefaultAsync(row => row.Version == desired, token);
        if (stored is null) return null;

        // The active snapshot carries today's draft version for the next edit. Historical snapshots keep their saved version.
        var reference = version is null ? Reference(stored) with { DraftVersion = draft.Version } : Reference(stored);
        return new(reference, ReadDocument(stored));
    }

    private sealed record DesignField(Guid Item, string Key, Guid? SourceRecord);

    private async Task<(DesignInputs Inputs, HashSet<(DraftItemId Item, string Field)> Wording)> DesignInputsAsync(
        Owner owner, Guid id, DesignTree tree, CancellationToken token, bool includePreviouslySelected = false,
        TemplateRecipe? recipe = null, DesignField[]? restoredFields = null)
    {
        var fields = restoredFields ?? await Fields(owner, id)
            .Select(row => new DesignField(row.Item, row.Key, row.SourceRecord)).ToArrayAsync(token);
        var sources = fields.Where(row => row.SourceRecord.HasValue).Select(row => row.SourceRecord.GetValueOrDefault())
            .Distinct().ToArray();
        var records = await db.Set<ProfileRecord>().AsNoTracking()
            .Where(row => row.WorkspaceId == owner.Workspace && sources.Contains(row.Id)).ToDictionaryAsync(row => row.Id, token);
        var authorized = await EligibleFields(LatestVersions(owner, sources))
            .Select(row => new { row.Id, row.Key, row.Descriptive })
            .ToDictionaryAsync(row => (row.Id, row.Key), row => row.Descriptive, token);
        var itemBySource = fields.Where(row => row.SourceRecord.HasValue).DistinctBy(row => row.SourceRecord)
            .ToDictionary(row => row.SourceRecord.GetValueOrDefault(), row => new DraftItemId(tree.Draft, row.Item.ToString()));
        var wording = new HashSet<(DraftItemId Item, string Field)>();
        var items = ImmutableDictionary.CreateBuilder<DraftItemId, DesignSelection>();
        foreach (var group in fields.GroupBy(row => row.Item))
        {
            var item = new DraftItemId(tree.Draft, group.Key.ToString());
            var record = group.First().SourceRecord is { } source ? records[source] : null;
            var fieldsForItem = ImmutableHashSet.CreateBuilder<FieldKey>();
            var links = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
            foreach (var field in group)
            {
                if (record is null)
                {
                    fieldsForItem.Add(new(field.Key));
                    continue;
                }
                var eligible = authorized.TryGetValue((record.Id, field.Key), out var descriptive);
                if (!eligible && !includePreviouslySelected) continue;
                fieldsForItem.Add(new(field.Key));
                if (eligible && ProfileRules.AllowsDraftWording(record.Kind, field.Key, descriptive))
                    wording.Add((item, field.Key));
                if (field.Key is "website" or "social" or "verificationUrl" or "links") links.Add(field.Key);
            }
            items.Add(item, new(record?.Kind, fieldsForItem.ToImmutable())
            {
                Parent = record?.ParentId is { } parent ? itemBySource.GetValueOrDefault(parent) : null,
                Links = links.ToImmutable()
            });
        }

        var components = tree.Nodes.Values.Select(node => node.Component)
            .Concat(recipe?.Regions.SelectMany(region => region.Sections.Select(section => section.Component)) ?? [])
            .Where(key => Guid.TryParseExact(key.Id, "D", out _)).ToHashSet();
        var ids = components.Select(key => Guid.Parse(key.Id)).Distinct().ToArray();
        var custom = ImmutableDictionary.CreateBuilder<ComponentKey, CustomComponentDefinition>();
        if (ids.Length > 0)
        {
            var versions = components.Select(key => key.Version).Distinct().ToArray();
            var rows = await db.Set<CustomComponentRow>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace &&
                ids.Contains(row.Id) && versions.Contains(row.Version)).ToArrayAsync(token);
            foreach (var row in rows)
            {
                var key = new ComponentKey(row.Id.ToString(), row.Version);
                if (!row.Archived && components.Contains(key) && CustomComponentDefinition.Read(row.Definition) is { } definition)
                    custom.Add(key, definition);
            }
        }
        var themes = await StudioThemesAsync(owner, tree.Nodes.Values.Select(node => node.Scope?.Preset)
            .Append(tree.Theme).Append(recipe?.SuggestedTheme).OfType<ThemeKey>(), token);
        return (new() { Items = items.ToImmutable(), CustomComponents = custom.ToImmutable(), Themes = themes, Fonts = StudioFonts }, wording);
    }

    private static bool ValidCaptions(PlacementCaption[] captions, DraftPlacementRow[] index, DesignInputs inputs,
        HashSet<(DraftItemId Item, string Field)> wording, DraftId draft)
    {
        var placements = index.ToDictionary(row => row.Placement, row => new DraftItemId(draft, row.Item.ToString()));
        return captions.All(caption => placements.TryGetValue(caption.Placement, out var item) &&
            inputs.Items[item].Fields.Contains(new(caption.Field)) &&
            (caption.Text is null || wording.Contains((item, caption.Field))));
    }

    private async Task<bool> AllowsArchivedPlacementsAsync(Owner owner, DraftRow draft, DraftDesignDocument design,
        CancellationToken token)
    {
        var custom = design.Nodes.Where(entry => Guid.TryParseExact(entry.Component, "D", out _)).ToArray();
        if (custom.Length == 0) return true;
        var ids = custom.Select(entry => Guid.Parse(entry.Component)).Distinct().ToArray();
        var versions = db.Set<CustomComponentRow>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace && ids.Contains(row.Id));
        var archived = (await versions.Where(row => row.Archived && !versions.Any(next => next.Id == row.Id && next.Version > row.Version))
            .Select(row => row.Id).ToArrayAsync(token)).Select(id => id.ToString()).ToHashSet();
        if (archived.Count == 0) return true;
        if (draft.DesignVersion is not { } version) return false;
        var active = ReadDocument(await Designs(owner, draft.Id).SingleAsync(row => row.Version == version, token));
        var pinned = active.Nodes.Where(entry => entry.Placement != null)
            .Select(entry => (entry.Placement, entry.Component, entry.ComponentVersion)).ToHashSet();
        return custom.Where(entry => archived.Contains(entry.Component))
            .All(entry => pinned.Contains((entry.Placement, entry.Component, entry.ComponentVersion)));
    }

    private async Task CopyDesignAsync(Owner owner, DraftRow source, DraftRow target, Dictionary<Guid, Guid> items, CancellationToken token)
    {
        if (source.DesignVersion is not { } version) return;
        var row = await Designs(owner, source.Id).SingleAsync(row => row.Version == version, token);
        var document = ReadDocument(row);
        await CopyDesignVersionAsync(owner, row, target, items, document, token);
    }

    private async Task CopyDesignVersionAsync(Owner owner, DraftDesignRow row, DraftRow target,
        Dictionary<Guid, Guid> items, DraftDesignDocument document, CancellationToken token)
    {
        var nodes = document.Nodes.ToDictionary(entry => entry.Id, _ => NewDesignId(), StringComparer.Ordinal);
        var placements = document.Nodes.Where(entry => entry.Placement is not null)
            .ToDictionary(entry => entry.Placement!, _ => NewDesignId(), StringComparer.Ordinal);
        var copy = document with
        {
            Root = nodes[document.Root],
            Unplaced = [.. document.Unplaced.Select(node => nodes[node])],
            Captions = [.. document.Captions.Select(caption => caption with { Placement = placements[caption.Placement] })],
            Nodes = [.. document.Nodes.Select(entry => entry with
            {
                Id = nodes[entry.Id],
                Children = [.. entry.Children.Select(child => child with { Node = nodes[child.Node] })],
                Item = entry.Item is { } item ? items[item] : null,
                Placement = entry.Placement is { } placement ? placements[placement] : null
            })]
        };
        var index = await Placements(owner, row.DraftId, row.Version).ToArrayAsync(token);
        // Write the fork with a null pointer before inserting the design it references.
        // WriteAsync owns the surrounding transaction and saves the new pointer.
        await db.SaveChangesAsync(token);
        db.Entry(target).Property(d => d.DesignVersion).CurrentValue = 1;
        db.Add(new DraftDesignRow(owner.Workspace, target.Id, 1, target.Version, JsonSerializer.Serialize(copy, DesignJson)));
        db.AddRange(index.Select(entry => entry with
        {
            DraftId = target.Id,
            DesignVersion = 1,
            Node = nodes[entry.Node],
            Placement = placements[entry.Placement],
            Item = items[entry.Item]
        }));
    }

    private IQueryable<DraftDesignRow> Designs(Owner owner, Guid id) => db.Set<DraftDesignRow>().AsNoTracking()
        .Where(row => row.WorkspaceId == owner.Workspace && row.DraftId == id);

    private IQueryable<DraftPlacementRow> Placements(Owner owner, Guid id, int version) => db.Set<DraftPlacementRow>().AsNoTracking()
        .Where(row => row.WorkspaceId == owner.Workspace && row.DraftId == id && row.DesignVersion == version);

    private static string NewDesignId() => Guid.NewGuid().ToString("N");
    private static DraftDesignVersion Reference(DraftDesignRow row) => new(row.DraftId, row.SavedDraftVersion, row.Version);

    private static DraftDesignDocument ReadDocument(DraftDesignRow row) =>
        JsonSerializer.Deserialize<DraftDesignDocument>(row.Document, DesignJson) ??
        throw new InvalidOperationException("Stored design is unavailable.");
}
