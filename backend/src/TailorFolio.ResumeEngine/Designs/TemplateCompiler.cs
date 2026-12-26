using System.Collections.Immutable;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.ResumeEngine.Designs;

public static class TemplateCompiler
{
    private const int MaxRegions = 12;
    private const int MaxSections = 64;

    /// <summary>
    /// Builds a candidate from the current draft's active and unplaced selections. Review entries must be
    /// resolved before delivery. The caller owns actor checks, approval and the version-checked save.
    /// </summary>
    public static TemplateCompilation Compile(TemplateRecipe recipe, DesignTree current, DesignInputs inputs,
        bool useSuggestedTheme = false, DesignLimits? limits = null)
    {
        var issue = Validate(recipe, inputs);
        if (issue is not null) return new(null, issue);
        var resolved = DesignResolver.Resolve(current, inputs, limits);
        if (resolved.Design is not { } design) return new(null, resolved.Issue);

        var plan = new TemplateRemapping(recipe, current, design.Tree, inputs).Build();
        var suggested = recipe.SuggestedTheme;
        if (suggested is not null && suggested != plan.Tree.Theme)
        {
            var withTheme = plan.Tree with { Theme = suggested };
            issue = DesignResolver.Resolve(withTheme, inputs, limits).Issue;
            if (issue is not null) return new(null, issue);
            if (useSuggestedTheme) return new(plan with { Tree = withTheme }, null);
        }
        issue = DesignResolver.Resolve(plan.Tree, inputs, limits).Issue;
        return issue is null ? new(plan, null) : new(null, issue);
    }

    internal static RecordKind? Kind(ComponentKey key, DesignInputs inputs) =>
        RecordComponents.FindKind(key) ?? inputs.CustomComponents.GetValueOrDefault(key)?.RecordKind;

    internal static TemplatePurpose Purpose(string? label, RecordKind? kind) =>
        label == "highlights" && AllowsHighlights(kind) ? TemplatePurpose.Highlights : TemplatePurpose.Main;

    private static bool AllowsHighlights(RecordKind? kind) => kind is RecordKind.Project or RecordKind.Employment;

    internal static DesignIssue? Validate(TemplateRecipe recipe, DesignInputs inputs)
    {
        if (recipe.Schema != 1) return new("TEMPLATE_SCHEMA", "Choose a supported template schema.");
        var count = recipe.Regions.IsDefault ? 0 : recipe.Regions.Length;
        var validLayout = recipe.Layout switch
        {
            TemplateLayout.SingleColumn => count == 1,
            TemplateLayout.SequentialColumns => count is >= 2 and <= MaxRegions,
            TemplateLayout.Sidebar => count == 2,
            _ => false
        };
        if (!validLayout || recipe.Summary && !recipe.Identity)
            return new("TEMPLATE_LAYOUT", "Choose a supported arrangement of regions and identity slots.");
        if (recipe.SuggestedTheme is { } theme && !inputs.Themes.ContainsKey(theme))
            return new("THEME_UNAVAILABLE", "Choose an authorized suggested theme version.");

        var slots = new HashSet<(RecordKind, TemplatePurpose)>();
        foreach (var region in recipe.Regions)
        {
            if (region is null || region.Sections.IsDefault || region.Sections.Length > MaxSections ||
                region.Weight is < 1 or > DesignGrammar.MaxColumnWeight ||
                recipe.Layout == TemplateLayout.SingleColumn && region.Weight != 1)
                return new("TEMPLATE_REGION", "Use a supported region weight and section list.");
            var issue = ValidateTokens(region.Overrides, inputs, page: false);
            if (issue is not null) return issue;
            foreach (var section in region.Sections)
            {
                if (section?.Component is not { } component || section.Kind == RecordKind.About ||
                    !Enum.IsDefined(section.Purpose) ||
                    section.Purpose == TemplatePurpose.Highlights && !AllowsHighlights(section.Kind) ||
                    Kind(component, inputs) != section.Kind ||
                    DesignGrammar.Role(component, inputs) != DesignRole.Record)
                    return new("TEMPLATE_COMPONENT", "Choose an authorized component version for this record kind.");
                if (section.Variant is not (null or "standard") &&
                    (section.Variant != "compact" || RecordComponents.FindKind(component) is null))
                    return new("UNSUPPORTED_VARIANT", "Choose a supported template component variant.");
                if (!slots.Add((section.Kind, section.Purpose)))
                    return new("TEMPLATE_SECTION", "Use one repeat slot per record kind and purpose.");
                issue = ValidateTokens(section.Overrides, inputs, page: false) ??
                    ValidateTokens(section.BlockOverrides, inputs, page: false);
                if (issue is not null) return issue;
            }
        }
        return ValidateTokens(recipe.LayoutOverrides, inputs, page: false) ??
            ValidateTokens(recipe.Overrides, inputs, page: null) ??
            ValidateTokens(recipe.PageOverrides, inputs, page: true);
    }

    private static DesignIssue? ValidateTokens(ImmutableDictionary<StyleToken, StyleValue> tokens,
        DesignInputs inputs, bool? page)
    {
        if (tokens is null) return new("INVALID_TOKEN", "Provide a map of declared style tokens.");
        foreach (var (token, value) in tokens.OrderBy(entry => entry.Key))
        {
            if (page is { } pageOnly && TokenSchema.IsPage(token) != pageOnly || !TokenSchema.Accepts(token, value))
                return new("INVALID_TOKEN", "Use a valid token in its declared template scope.") { TokenPath = [token] };
            if (value is StyleFont font && !inputs.Fonts.Contains(font.Face))
                return new("FONT_UNAVAILABLE", "Choose an authorized font face version.") { TokenPath = [token] };
        }
        return null;
    }
}
