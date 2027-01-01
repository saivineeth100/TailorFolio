using System.Collections.Immutable;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.Persistence.Operations;
using TailorFolio.ResumeEngine.Designs;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore : IDesignStudio
{
    public async Task<StudioResult<StudioDraft>> OpenAsync(Owner owner, Guid draft, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return new(null, "NOT_FOUND");
        var stored = await Drafts(owner).SingleOrDefaultAsync(row => row.Id == draft, token);
        if (stored is null) return new(null, "NOT_FOUND");
        var designId = new DraftId(owner.Workspace.ToString(), draft.ToString());
        var current = stored.DesignVersion is { } version
            ? ReadDocument(await Designs(owner, draft).SingleAsync(row => row.Version == version, token))
            : InitialDesign(designId, [], new());
        var tree = current.ToTree(designId);
        if (tree is null) return new(null, "INVALID_DESIGN");
        var (inputs, _) = await DesignInputsAsync(owner, draft, tree, token, includePreviouslySelected: true);
        var itemIds = await OrderedDraftItemsAsync(owner, draft, token);
        if (stored.DesignVersion is null)
            current = InitialDesign(designId, itemIds, inputs);
        var items = itemIds.Select(item =>
        {
            var selection = inputs.Items[new(designId, item.ToString())];
            return new StudioItem(item, selection.Kind, [.. selection.Fields.Select(field => field.Value).Order()]);
        }).ToArray();
        return new(new(new(draft, stored.Version, stored.DesignVersion ?? 0), current, items), null);
    }

    public async Task<StudioResult<DocumentPreview>> PreviewCandidateAsync(Owner owner, Guid draft, StudioCandidate request,
        CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var (tree, error) = await ReadCandidateAsync(owner, draft, request.ExpectedVersion, request.Design, token);
        if (tree is null) return new(null, error);
        var preview = await ResolveDocumentAsync(owner, draft, request.Design, tree, token);
        return new(preview.Preview, preview.Issue?.Code);
    }

    public async Task<StudioResult<StudioLayout>> ApplyTemplateAsync(Owner owner, Guid draft, ApplyStudioTemplate request,
        CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var (tree, error) = await ReadCandidateAsync(owner, draft, request.ExpectedVersion, request.Design, token);
        if (tree is null) return new(null, error);
        var recipe = request.Template is { } version ? await StudioTemplateAsync(owner, version, token) : null;
        if (recipe is null) return new(null, "NOT_FOUND");
        var (inputs, _) = await DesignInputsAsync(owner, draft, tree, token,
            includePreviouslySelected: true, recipe: recipe);
        var compiled = TemplateCompiler.Compile(recipe, tree, inputs, request.ApplyTheme);
        if (compiled.Plan is not { } plan) return new(null, compiled.Issue?.Code ?? "INVALID_TEMPLATE");
        var design = PortableDocument(plan.Tree, request.Design.Captions) with { Template = request.Template };
        var review = plan.Review.Select(entry => new StudioPlacementReview(entry.Node.Value, entry.Reason.ToString()));
        var changedStyles = tree.Nodes
            .Where(pair => pair.Value.Item is not null && plan.Tree.Nodes.TryGetValue(pair.Key, out var node) &&
                (pair.Value.Component != node.Component || VariantOf(pair.Value) != VariantOf(node)))
            .OrderBy(pair => pair.Key.Value, StringComparer.Ordinal)
            .Select(pair => new StudioPlacementReview(pair.Key.Value, "BlockStyleChanged"));
        var pageStyleChanged = tree.PageOverrides.Any(pair =>
            !plan.Tree.PageOverrides.TryGetValue(pair.Key, out var value) || value != pair.Value);
        var notices = review.Concat(changedStyles);
        if (pageStyleChanged) notices = notices.Append(new(design.Root, "PageStyleChanged"));
        return new(new(design, notices.ToArray()), null);
    }

    private static string? VariantOf(DesignNode node) =>
        node.Variant ?? RecordComponents.Variants(node.Component).FirstOrDefault()?.Id;

    private async Task<(DesignTree? Tree, string? Error)> ReadCandidateAsync(Owner owner, Guid id, int version,
        DraftDesignDocument? document, CancellationToken token)
    {
        if (document?.ToTree(new(owner.Workspace.ToString(), id.ToString())) is not { } tree)
            return (null, "INVALID_DESIGN");
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return (null, "NOT_FOUND");
        var draft = await Drafts(owner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (draft is null) return (null, "NOT_FOUND");
        return draft.Version == version ? (tree, null) : (null, "VERSION_MISMATCH");
    }

    private Task<Guid[]> OrderedDraftItemsAsync(Owner owner, Guid draft, CancellationToken token) =>
        Fields(owner, draft).GroupBy(row => row.Item).OrderBy(group => group.Min(row => row.Position))
            .Select(group => group.Key).ToArrayAsync(token);

    private static DraftDesignDocument InitialDesign(DraftId draft, Guid[] order, DesignInputs inputs)
    {
        var root = NewDesignId();
        var page = NewDesignId();
        var body = NewDesignId();
        var children = new List<DesignChild>();
        var nodes = new List<DesignEntry>
        {
            new(root, "document", 1, [new(page, DesignSlot.Page)]),
            new(page, "page-layout", 1, [new(body, DesignSlot.Body)])
        };
        var components = RecordComponents.Keys.Select(key => RecordComponents.Find(key)!)
            .GroupBy(record => record.Kind)
            .ToDictionary(group => group.Key, group => group.MaxBy(record => record.Version)!);
        var section = new List<DesignChild>();
        RecordKind? sectionKind = null;
        void FinishSection()
        {
            if (sectionKind is not { } kind || section.Count == 0) return;
            var id = NewDesignId();
            nodes.Add(new(id, "section", 1, [.. section]) { LabelKey = kind.ToString().ToLowerInvariant() });
            children.Add(new(id, DesignSlot.Content));
            section.Clear();
        }

        foreach (var item in order)
        {
            var selection = inputs.Items[new(draft, item.ToString())];
            var record = selection.Kind is { } kind ? components[kind] : null;
            var group = record is { Inline: false } ? record.Kind : (RecordKind?)null;
            if (group != sectionKind)
            {
                FinishSection();
                sectionKind = group;
            }
            var key = record is null ? new ComponentKey("text", 1) : new ComponentKey(record.Id, record.Version);
            var id = NewDesignId();
            var nested = Array.Empty<DesignChild>();
            if (selection.Kind == RecordKind.About && selection.Fields.Contains(new("summary")))
            {
                var summary = NewDesignId();
                nested = [new(summary, DesignSlot.Summary)];
                // The summary has its own placement on the same About item.
                nodes.Add(new(summary, "summary-block", 1, []) { Item = item, Placement = NewDesignId() });
            }
            nodes.Add(new(id, key.Id, key.Version, nested)
            {
                Item = item,
                Placement = NewDesignId(),
                Fields = selection.Kind is null ? ImmutableDictionary<string, string>.Empty.Add("text", "text") : null
            });
            (sectionKind is null ? children : section).Add(new(id, DesignSlot.Content));
        }
        FinishSection();
        nodes.Add(new(body, "stack", 1, [.. children]));
        return new(1, root, [.. nodes], []);
    }

    private static DraftDesignDocument PortableDocument(DesignTree tree, PlacementCaption[] captions)
    {
        var nodes = tree.Nodes.OrderBy(pair => pair.Key.Value, StringComparer.Ordinal).Select(pair =>
        {
            var node = pair.Value;
            return new DesignEntry(pair.Key.Value, node.Component.Id, node.Component.Version,
                [.. node.Children.Select(edge => new DesignChild(edge.Node.Value, edge.Slot))])
            {
                Item = node.Item is { } item ? Guid.Parse(item.Value) : null,
                Placement = node.Placement?.Value,
                Fields = node.Fields.ToImmutableDictionary(field => field.Key, field => field.Value.Value),
                LinkKey = node.LinkKey,
                Variant = node.Variant,
                SectionDefault = node.SectionDefault,
                LabelKey = node.LabelKey,
                ColumnWeight = node.ColumnWeight,
                Scope = node.Scope,
                Overrides = node.Overrides
            };
        }).ToArray();
        var placements = nodes.Select(node => node.Placement).OfType<string>().ToHashSet();
        return new(tree.Schema, tree.Root.Value, nodes, [.. tree.Unplaced.Select(node => node.Value)])
        {
            Theme = tree.Theme,
            Overrides = tree.Overrides,
            PageOverrides = tree.PageOverrides,
            Captions = [.. captions.Where(caption => placements.Contains(caption.Placement))]
        };
    }
}
