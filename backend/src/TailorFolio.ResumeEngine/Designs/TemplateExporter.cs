using System.Collections.Immutable;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.ResumeEngine.Designs;

public static class TemplateExporter
{
    /// <summary>
    /// Captures reusable structure from an authorized design. The result contains catalog selectors and
    /// typed style declarations, with no draft identities, field bindings, private labels or link slots.
    /// </summary>
    public static TemplateExport Export(DesignTree source, DesignInputs inputs, TemplateDependencies reusable,
        DesignLimits? limits = null)
    {
        var resolved = DesignResolver.Resolve(source, inputs, limits);
        if (resolved.Design is not { } design) return new(null, resolved.Issue);
        var tree = design.Tree;
        var (_, bodyEdge) = TemplateStructure.PageBody(tree, source.Root);
        var body = TemplateStructure.Unwrap(tree, bodyEdge.Node);
        var bodyNode = tree.Nodes[body];
        var content = bodyNode.Component.Id == "stack" ? bodyNode.Children : [new(body)];
        var children = content.Select(edge => tree.Nodes[TemplateStructure.Unwrap(tree, edge.Node)]).ToArray();
        var identity = children.FirstOrDefault(node => node.Component.Id == "about-record");
        var main = children.Length == 2 && identity is not null ? children.SingleOrDefault(node => node.Component.Id == "stack") : null;

        var layout = TemplateLayout.SingleColumn;
        var layoutOverrides = ThemeVersion.EmptyTokens;
        var regionNodes = new List<(DesignNode Node, ImmutableArray<DesignEdge> Content)>
        {
            main is null ? (bodyNode, content) : (main, main.Children)
        };
        var columns = children.Where(node => node.Component.Id == "columns").ToArray();
        if (columns.Length > 0)
        {
            if (columns.Length != 1 || content.Length != (identity is null ? 1 : 2))
                return UnsupportedLayout();
            var column = columns[0];
            layoutOverrides = column.Overrides;
            regionNodes = [.. column.Children.Select(edge => tree.Nodes[TemplateStructure.Unwrap(tree, edge.Node)])
                .Select(node => (node, node.Children))];
            var sidebars = regionNodes.Count(region => region.Node.Component.Id == "sidebar");
            if (sidebars > 0 && (sidebars != 1 || regionNodes.Count != 2 || regionNodes[1].Node.Component.Id != "sidebar"))
                return UnsupportedLayout();
            layout = sidebars == 1 ? TemplateLayout.Sidebar : TemplateLayout.SequentialColumns;
        }

        var regions = ImmutableArray.CreateBuilder<TemplateRegion>();
        foreach (var (region, edges) in regionNodes)
        {
            var (sections, issue) = CollectSections(tree, edges, inputs, reusable);
            if (issue is not null) return new(null, issue);
            regions.Add(new(sections)
            {
                Weight = region.ColumnWeight ?? 1,
                Overrides = region.Overrides
            });
        }

        // Build the recipe from known structural settings. Neither DesignNode nor DesignTree crosses this boundary.
        var recipe = new TemplateRecipe(layout, regions.ToImmutable())
        {
            Identity = identity is not null,
            Summary = identity?.Children.Any(edge => edge.Slot == DesignSlot.Summary) == true,
            SuggestedTheme = source.Theme,
            LayoutOverrides = layoutOverrides,
            Overrides = source.Overrides,
            PageOverrides = source.PageOverrides
        };
        if (recipe.SuggestedTheme is { } theme && !ReusableTheme(theme, inputs, reusable))
            return new(null, new("TEMPLATE_DEPENDENCY", "Choose a theme and base themes approved for reuse."));
        var fonts = regions.SelectMany(region => region.Overrides.Values.Concat(
                region.Sections.SelectMany(section => section.Overrides.Values.Concat(section.BlockOverrides.Values))))
            .Concat(recipe.LayoutOverrides.Values).Concat(recipe.Overrides.Values).Concat(recipe.PageOverrides.Values).OfType<StyleFont>();
        if (fonts.Any(font => !reusable.Fonts.Contains(font.Face)))
            return new(null, new("TEMPLATE_DEPENDENCY", "Choose a font approved for reuse."));

        var recipeIssue = TemplateCompiler.Validate(recipe, inputs);
        return recipeIssue is null ? new(recipe, null) : new(null, recipeIssue);
    }

    private static (ImmutableArray<TemplateSection> Sections, DesignIssue? Issue) CollectSections(ValidatedDesign tree,
        ImmutableArray<DesignEdge> edges, DesignInputs inputs, TemplateDependencies reusable)
    {
        var sections = new List<TemplateSection>();
        var slots = new Dictionary<(RecordKind Kind, TemplatePurpose Purpose), int>();
        foreach (var edge in edges)
        {
            var node = tree.Nodes[TemplateStructure.Unwrap(tree, edge.Node)];
            var group = node.Component.Id == "section" ? node : null;
            var records = group is null ? [TemplateStructure.Unwrap(tree, edge.Node)] : group.Children
                .Select(child => TemplateStructure.Unwrap(tree, child.Node));
            foreach (var recordId in records)
            {
                var record = tree.Nodes[recordId];
                if (record.Component.Id is "columns" or "stack")
                    return ([], UnsupportedLayout().Issue);
                if (TemplateCompiler.Kind(record.Component, inputs) is not { } kind || kind == RecordKind.About) continue;
                if (RecordComponents.FindKind(record.Component) is null && !reusable.Components.Contains(record.Component))
                    return ([], new("TEMPLATE_DEPENDENCY", "Choose an exact component version approved for reuse."));

                var purpose = TemplateCompiler.Purpose(group?.LabelKey, kind);
                var section = new TemplateSection(kind, record.Component)
                {
                    Purpose = purpose,
                    Variant = tree.VariantFor(recordId),
                    Overrides = group?.Overrides ?? ThemeVersion.EmptyTokens,
                    BlockOverrides = record.Overrides
                };
                if (slots.TryGetValue((kind, purpose), out var index))
                {
                    var existing = sections[index];
                    if (existing.Component != section.Component ||
                        (existing.Variant ?? "standard") != (section.Variant ?? "standard") ||
                        !SameTokens(existing.Overrides, section.Overrides))
                        return ([], new("TEMPLATE_SECTION", "Choose one component, variant and style for this repeat slot."));
                    // A repeat slot can keep only overrides shared by all its examples.
                    sections[index] = existing with
                    {
                        BlockOverrides = existing.BlockOverrides.RemoveRange(existing.BlockOverrides
                            .Where(pair => section.BlockOverrides.GetValueOrDefault(pair.Key) != pair.Value).Select(pair => pair.Key))
                    };
                    continue;
                }
                slots.Add((kind, purpose), sections.Count);
                sections.Add(section);
            }
        }
        return ([.. sections], null);
    }

    private static bool SameTokens(ImmutableDictionary<StyleToken, StyleValue> first,
        ImmutableDictionary<StyleToken, StyleValue> second) =>
        first.Count == second.Count && first.All(pair => second.GetValueOrDefault(pair.Key) == pair.Value);

    private static bool ReusableTheme(ThemeKey theme, DesignInputs inputs, TemplateDependencies reusable)
    {
        // The design resolver has already validated the chain, including its cycle and depth bounds.
        for (ThemeKey? key = theme; key is not null; key = inputs.Themes[key].Base)
        {
            if (!reusable.Themes.Contains(key) ||
                inputs.Themes[key].Tokens.Values.OfType<StyleFont>().Any(font => !reusable.Fonts.Contains(font.Face)))
                return false;
        }
        return true;
    }

    private static TemplateExport UnsupportedLayout() =>
        new(null, new("TEMPLATE_LAYOUT", "Choose a single column, ordered columns or a main column and sidebar."));
}
