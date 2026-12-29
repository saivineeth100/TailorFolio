using System.Collections.Immutable;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.ResumeEngine.Designs;

internal sealed class TemplateRemapping(TemplateRecipe recipe, DesignTree current, ValidatedDesign design, DesignInputs inputs)
{
    private readonly ImmutableDictionary<NodeId, DesignNode>.Builder nodes = ImmutableDictionary.CreateBuilder<NodeId, DesignNode>();
    private readonly List<Selection> selections = [];
    private readonly HashSet<NodeId> used = [];
    private readonly Dictionary<NodeId, TemplateReview> reviews = [];
    private readonly Dictionary<DraftItemId, PlacementId> activePlacements = [];

    private sealed record Selection(NodeId Root, NodeId Record, RecordKind? Kind, TemplatePurpose Purpose, NodeId? Section);

    internal TemplatePlan Build()
    {
        var (page, body) = TemplateStructure.PageBody(design, current.Root);
        Collect(body.Node);
        foreach (var unplaced in current.Unplaced) Collect(unplaced);

        var identity = BuildIdentity();
        var regions = recipe.Regions.Select(BuildRegion).ToArray();
        // Keep active manual blocks in their existing order without adding text to a recipe.
        if (recipe.IncludeText)
        {
            var manual = regions[0].ToBuilder();
            foreach (var selection in selections)
            {
                if (selection.Kind is not null || design.Nodes[selection.Record].Component.Id != "text" ||
                    !design.ActiveOrder.Contains(selection.Record)) continue;
                Copy(selection.Root);
                used.Add(selection.Root);
                manual.Add(new(selection.Root, DesignSlot.Content));
            }
            regions[0] = manual.ToImmutable();
        }
        var newBody = Arrange(identity, regions);
        CopyReplacingBody(page, body with { Node = newBody });

        var unplacedNodes = ImmutableArray.CreateBuilder<NodeId>();
        var preservedSections = new Dictionary<NodeId, List<DesignEdge>>();
        foreach (var selection in selections.Where(selection => !used.Contains(selection.Root)))
        {
            Copy(selection.Root);
            if (selection.Section is { } oldSection)
            {
                if (!preservedSections.TryGetValue(oldSection, out var children))
                {
                    children = [];
                    preservedSections.Add(oldSection, children);
                    unplacedNodes.Add(oldSection);
                }
                children.Add(new(selection.Root, DesignSlot.Content));
            }
            else unplacedNodes.Add(selection.Root);
            if (reviews.ContainsKey(selection.Root)) continue;
            var item = design.Nodes[selection.Record].Item;
            var active = item is not null && selection.Kind != RecordKind.About
                ? activePlacements.GetValueOrDefault(item) : null;
            reviews.Add(selection.Root, active is null ? Review(selection, TemplateReviewReason.NeedsPlacement) :
                Review(selection, TemplateReviewReason.ExtraPlacement, active));
        }
        foreach (var (section, children) in preservedSections)
            nodes.Add(section, design.Nodes[section] with { Children = [.. children] });

        return new(current with
        {
            Nodes = nodes.ToImmutable(),
            Unplaced = unplacedNodes.ToImmutable(),
            Overrides = recipe.Overrides.SetItems(current.Overrides),
            PageOverrides = recipe.PageOverrides
        }, [.. selections.Where(selection => reviews.ContainsKey(selection.Root)).Select(selection => reviews[selection.Root])]);
    }

    private void Collect(NodeId id, NodeId? section = null)
    {
        var record = TemplateStructure.Unwrap(design, id);
        var node = design.Nodes[record];
        switch (node.Component.Id)
        {
            case "stack":
            case "columns":
            case "column":
            case "sidebar":
                foreach (var child in node.Children) Collect(child.Node, section);
                break;
            case "section":
                foreach (var child in node.Children) Collect(child.Node, record);
                break;
            default:
                // Layout membership never grants access to other records in the selection catalog.
                var kind = node.Item is { } item ? inputs.Items[item].Kind : null;
                var label = section is { } parent ? design.Nodes[parent].LabelKey : null;
                if (node.Item is not null)
                    selections.Add(new(id, record, kind, TemplateCompiler.Purpose(label, kind), section));
                break;
        }
    }

    private NodeId? BuildIdentity()
    {
        if (!recipe.Identity) return null;
        var identity = selections.FirstOrDefault(selection => selection.Kind == RecordKind.About &&
            design.Nodes[selection.Record].Component.Id == "about-record");
        if (identity is null) return null;
        var node = design.Nodes[identity.Record];
        var children = node.Children;
        if (!recipe.Summary)
        {
            foreach (var child in children.Where(edge => edge.Slot == DesignSlot.Summary))
                selections.Add(new(child.Node, TemplateStructure.Unwrap(design, child.Node), RecordKind.About, TemplatePurpose.Main, null));
            children = [.. children.Where(edge => edge.Slot != DesignSlot.Summary)];
        }
        else if (!children.Any(edge => edge.Slot == DesignSlot.Summary))
        {
            var summary = selections.FirstOrDefault(selection => design.Nodes[selection.Record].Component.Id == "summary-block" &&
                design.Nodes[selection.Record].Item == node.Item);
            if (summary is not null)
            {
                used.Add(summary.Root);
                children = children.Add(new(summary.Root, DesignSlot.Summary));
            }
        }
        used.Add(identity.Root);
        Copy(identity.Root, identity.Record, node with { Children = children });
        return identity.Root;
    }

    private ImmutableArray<DesignEdge> BuildRegion(TemplateRegion region)
    {
        var sections = ImmutableArray.CreateBuilder<DesignEdge>();
        foreach (var section in region.Sections)
        {
            var placed = new Dictionary<DraftItemId, PlacementId>();
            var children = ImmutableArray.CreateBuilder<DesignEdge>();
            var overrides = section.Overrides;
            var sectionDefault = section.Variant is { } variant ? new RecordStyleDefault(section.Component, variant) : null;
            var matching = selections.Where(selection => selection.Kind == section.Kind &&
                selection.Purpose == section.Purpose && !used.Contains(selection.Root));
            foreach (var selection in matching)
            {
                var record = design.Nodes[selection.Record];
                if (record.Item is not { } item || record.Placement is not { } placement ||
                    DesignGrammar.Role(record.Component, inputs) != DesignRole.Record)
                    continue;
                if (placed.TryGetValue(item, out var active))
                {
                    reviews[selection.Root] = Review(selection, TemplateReviewReason.ExtraPlacement, active);
                    continue;
                }
                if (!CanUse(section, record, inputs.Items[item]))
                {
                    reviews[selection.Root] = Review(selection, TemplateReviewReason.IncompatibleComponent);
                    continue;
                }
                if (children.Count == 0 && selection.Section is { } oldSection)
                {
                    var previous = design.Nodes[oldSection];
                    overrides = overrides.SetItems(previous.Overrides);
                    if (previous.SectionDefault is { } chosen && chosen.Component.Id == section.Component.Id &&
                        DesignGrammar.AllowsVariant(section.Component, chosen.Variant))
                        sectionDefault = new(section.Component, chosen.Variant);
                }
                placed.Add(item, placement);
                activePlacements.TryAdd(item, placement);
                used.Add(selection.Root);
                Copy(selection.Root, selection.Record, record with
                {
                    Component = section.Component,
                    Variant = DesignGrammar.AllowsVariant(section.Component, record.Variant) ? record.Variant : null,
                    Overrides = section.BlockOverrides.SetItems(record.Overrides)
                });
                children.Add(new(selection.Root, DesignSlot.Content));
            }
            if (children.Count > 0)
                sections.Add(new(Add("section", children.ToImmutable(), overrides, label: section.Label, sectionDefault: sectionDefault), DesignSlot.Content));
        }
        return sections.ToImmutable();
    }

    private bool CanUse(TemplateSection section, DesignNode record, DesignSelection selected)
    {
        if (!inputs.CustomComponents.TryGetValue(section.Component, out var custom)) return true;
        if (record.Component == section.Component) return true;
        if (!record.Children.IsEmpty) return false;

        // A narrower recipe needs an owner decision before replacing existing selected wording.
        var mapped = custom.Blocks.SelectMany(block => block.Slots.Values).Select(binding => binding.Field).ToHashSet();
        var prior = inputs.CustomComponents.TryGetValue(record.Component, out var previous)
            ? previous.Blocks.SelectMany(block => block.Slots.Values).Select(binding => binding.Field)
            : selected.Fields;
        return mapped.IsSubsetOf(selected.Fields) && mapped.IsSupersetOf(prior);
    }

    private NodeId Arrange(NodeId? identity, ImmutableArray<DesignEdge>[] regions)
    {
        var intro = identity is { } id ? ImmutableArray.Create(new DesignEdge(id, DesignSlot.Content)) : [];
        // A starter can keep an empty drop target. The document projection skips empty regions.
        if (recipe.Layout == TemplateLayout.SingleColumn ||
            recipe.Layout == TemplateLayout.Sidebar && regions[1].IsEmpty && !recipe.KeepEmptySidebar)
        {
            var overrides = recipe.LayoutOverrides.SetItems(recipe.Regions[0].Overrides);
            if (intro.IsEmpty || overrides.IsEmpty)
                return Add("stack", [.. intro, .. regions[0]], overrides);
            var main = Add("stack", regions[0], overrides);
            return Add("stack", [.. intro, new(main, DesignSlot.Content)], ThemeVersion.EmptyTokens);
        }

        var columns = regions.Select((children, index) =>
        {
            var region = recipe.Regions[index];
            var component = recipe.Layout == TemplateLayout.Sidebar && index == 1 ? "sidebar" : "column";
            return new DesignEdge(Add(component, children, region.Overrides, weight: region.Weight), DesignSlot.Columns);
        });
        var layout = Add("columns", [.. columns], recipe.LayoutOverrides);
        return intro.IsEmpty ? layout : Add("stack", [.. intro, new(layout, DesignSlot.Content)], ThemeVersion.EmptyTokens);
    }

    private NodeId Add(string component, ImmutableArray<DesignEdge> children, ImmutableDictionary<StyleToken, StyleValue> overrides,
        string? label = null, int? weight = null, RecordStyleDefault? sectionDefault = null)
    {
        var id = new NodeId(current.Draft, Guid.NewGuid().ToString("N"));
        nodes.Add(id, new(new ComponentKey(component, 1))
        {
            Children = children,
            Overrides = overrides,
            LabelKey = label,
            SectionDefault = sectionDefault,
            ColumnWeight = weight
        });
        return id;
    }

    private void Copy(NodeId root, NodeId? replace = null, DesignNode? replacement = null)
    {
        var node = root == replace && replacement is not null ? replacement : design.Nodes[root];
        nodes.Add(root, node);
        foreach (var child in node.Children) Copy(child.Node, replace, replacement);
    }

    private void CopyReplacingBody(NodeId page, DesignEdge newBody)
    {
        var replacedPage = design.Nodes[page];
        replacedPage = replacedPage with
        {
            Children = [.. replacedPage.Children.Select(edge => edge.Slot == DesignSlot.Body ? newBody : edge)]
        };
        CopyOuter(current.Root);

        void CopyOuter(NodeId id)
        {
            var node = id == page ? replacedPage : design.Nodes[id];
            nodes.Add(id, node);
            foreach (var edge in node.Children)
                if (edge.Node != newBody.Node) CopyOuter(edge.Node);
        }
    }

    private TemplateReview Review(Selection selection, TemplateReviewReason reason, PlacementId? active = null)
    {
        var node = design.Nodes[selection.Record];
        return new(selection.Root, node.Item, selection.Kind, node.Placement, reason, active)
        {
            SuggestedSection = reason == TemplateReviewReason.NeedsPlacement && selection.Kind is { } kind &&
                kind != RecordKind.About ? new(kind, node.Component) { Purpose = selection.Purpose, Variant = node.Variant } : null
        };
    }
}
