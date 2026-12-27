using System.Collections.Immutable;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.ResumeEngine.Designs;

public enum DesignSlot { Page, Body, Header, Footer, Columns, Content, Records, Links, Summary }

public sealed record DesignEdge(NodeId Node, DesignSlot? Slot = null);

public sealed record RecordStyleDefault(ComponentKey Component, string Variant);

public sealed record DesignNode(ComponentKey Component)
{
    public ImmutableArray<DesignEdge> Children { get; init; } = [];
    public DraftItemId? Item { get; init; }
    public PlacementId? Placement { get; init; }
    public ImmutableDictionary<string, FieldKey> Fields { get; init; } = ImmutableDictionary<string, FieldKey>.Empty;
    public string? LinkKey { get; init; }
    public string? Variant { get; init; }
    public RecordStyleDefault? SectionDefault { get; init; }
    public string? LabelKey { get; init; }
    public int? ColumnWeight { get; init; }
    public ThemeScope? Scope { get; init; }
    public ImmutableDictionary<StyleToken, StyleValue> Overrides { get; init; } = ThemeVersion.EmptyTokens;
}

public sealed record DesignTree(DraftId Draft, NodeId Root, ImmutableDictionary<NodeId, DesignNode> Nodes)
{
    public int Schema { get; init; } = 1;
    public ImmutableArray<NodeId> Unplaced { get; init; } = [];
    public ThemeKey? Theme { get; init; }
    public ImmutableDictionary<StyleToken, StyleValue> Overrides { get; init; } = ThemeVersion.EmptyTokens;
    public ImmutableDictionary<StyleToken, StyleValue> PageOverrides { get; init; } = ThemeVersion.EmptyTokens;
}

/// <summary>Keys from one authorized draft item. A null kind represents original resume-only text.</summary>
public sealed record DesignSelection(RecordKind? Kind, ImmutableHashSet<FieldKey> Fields)
{
    public DraftItemId? Parent { get; init; }
    public ImmutableHashSet<string> Links { get; init; } = ImmutableHashSet<string>.Empty;
}

/// <summary>Exact versions, assets and item keys already authorized for this design. Contains no master values.</summary>
public sealed record DesignInputs
{
    public ImmutableDictionary<DraftItemId, DesignSelection> Items { get; init; } =
        ImmutableDictionary<DraftItemId, DesignSelection>.Empty;
    public ImmutableDictionary<ComponentKey, CustomComponentDefinition> CustomComponents { get; init; } =
        ImmutableDictionary<ComponentKey, CustomComponentDefinition>.Empty;
    public ImmutableDictionary<ThemeKey, ThemeVersion> Themes { get; init; } =
        ImmutableDictionary<ThemeKey, ThemeVersion>.Empty;
    public ImmutableDictionary<ComponentKey, ImmutableDictionary<StyleToken, StyleValue>> ComponentDefaults { get; init; } =
        ImmutableDictionary<ComponentKey, ImmutableDictionary<StyleToken, StyleValue>>.Empty;
    public ImmutableHashSet<FontFaceKey> Fonts { get; init; } = [];
}

public sealed record DesignLimits(int Nodes = 512, int Depth = 32);

public sealed record DesignIssue(string Code, string Message, NodeId? Node = null)
{
    public ImmutableArray<StyleToken> TokenPath { get; init; } = [];
    public ImmutableArray<ThemeKey> ThemePath { get; init; } = [];
}

public sealed record ValidatedDesign(
    ImmutableDictionary<NodeId, DesignNode> Nodes,
    ImmutableArray<NodeId> ActiveOrder,
    ImmutableDictionary<PlacementId, NodeId> Placements,
    ImmutableDictionary<LinkSlotId, NodeId> Links)
{
    public ImmutableDictionary<NodeId, string> InheritedVariants { get; init; } =
        ImmutableDictionary<NodeId, string>.Empty;

    public string? VariantFor(NodeId id) => Nodes[id].Variant ?? InheritedVariants.GetValueOrDefault(id);
}

public sealed record ResolvedDesign(
    ValidatedDesign Tree,
    ImmutableDictionary<StyleToken, EffectiveToken> Page,
    ImmutableDictionary<NodeId, NodeStyle> Styles);

public sealed record DesignResult(ResolvedDesign? Design, DesignIssue? Issue);
