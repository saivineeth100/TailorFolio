using System.Collections.Immutable;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.ResumeEngine.Designs;

public enum TemplateLayout { SingleColumn, SequentialColumns, Sidebar }
public enum TemplatePurpose { Main, Highlights }

/// <summary>A repeat slot for selected records of one kind. Its label comes from the catalog.</summary>
public sealed record TemplateSection(RecordKind Kind, ComponentKey Component)
{
    public TemplatePurpose Purpose { get; init; }
    public string? Variant { get; init; }
    public ImmutableDictionary<StyleToken, StyleValue> Overrides { get; init; } = ThemeVersion.EmptyTokens;

    public ImmutableDictionary<StyleToken, StyleValue> BlockOverrides { get; init; } = ThemeVersion.EmptyTokens;

    internal string Label => Purpose == TemplatePurpose.Highlights ? "highlights" : Kind switch
    {
        RecordKind.Employment => "experience",
        RecordKind.Project => "projects",
        RecordKind.Certification => "credentials",
        RecordKind.Skill => "skills",
        _ => Kind.ToString().ToLowerInvariant()
    };
}

public sealed record TemplateRegion(ImmutableArray<TemplateSection> Sections)
{
    public int Weight { get; init; } = 1;
    public ImmutableDictionary<StyleToken, StyleValue> Overrides { get; init; } = ThemeVersion.EmptyTokens;
}

/// <summary>Portable layout instructions. Region order defines reading order, with the sidebar last.</summary>
public sealed record TemplateRecipe(TemplateLayout Layout, ImmutableArray<TemplateRegion> Regions)
{
    public bool KeepEmptySidebar { get; init; }
    public bool IncludeText { get; init; }
    public int Schema { get; init; } = 1;
    public bool Identity { get; init; } = true;
    public bool Summary { get; init; } = true;
    public ThemeKey? SuggestedTheme { get; init; }
    public ImmutableDictionary<StyleToken, StyleValue> LayoutOverrides { get; init; } = ThemeVersion.EmptyTokens;
    public ImmutableDictionary<StyleToken, StyleValue> Overrides { get; init; } = ThemeVersion.EmptyTokens;
    public ImmutableDictionary<StyleToken, StyleValue> PageOverrides { get; init; } = ThemeVersion.EmptyTokens;
}

/// <summary>Exact dependencies approved for reuse in a template, in addition to built-in components.</summary>
public sealed record TemplateDependencies
{
    public ImmutableHashSet<ComponentKey> Components { get; init; } = [];
    public ImmutableHashSet<ThemeKey> Themes { get; init; } = [];
    public ImmutableHashSet<FontFaceKey> Fonts { get; init; } = [];
}

public sealed record TemplateExport(TemplateRecipe? Recipe, DesignIssue? Issue);

public enum TemplateReviewReason { NeedsPlacement, ExtraPlacement, IncompatibleComponent }

/// <summary>Recoverable content, with the surviving placement when two uses of an item would become one.</summary>
public sealed record TemplateReview(NodeId Node, DraftItemId? Item, RecordKind? Kind, PlacementId? Placement,
    TemplateReviewReason Reason, PlacementId? ActivePlacement = null)
{
    public TemplateSection? SuggestedSection { get; init; }
}

public sealed record TemplatePlan(DesignTree Tree, ImmutableArray<TemplateReview> Review);

public sealed record TemplateCompilation(TemplatePlan? Plan, DesignIssue? Issue);
