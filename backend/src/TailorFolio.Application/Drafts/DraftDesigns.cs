using System.Collections.Immutable;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.Application.Drafts;

public sealed record DesignChild(string Node, DesignSlot? Slot = null);

public sealed record DesignEntry(string Id, string Component, int ComponentVersion, DesignChild[] Children)
{
    public Guid? Item { get; init; }
    public string? Placement { get; init; }
    public ImmutableDictionary<string, string>? Fields { get; init; }
    public string? LinkKey { get; init; }
    public string? Variant { get; init; }
    public RecordStyleDefault? SectionDefault { get; init; }
    public string? LabelKey { get; init; }
    public int? ColumnWeight { get; init; }
    public ThemeScope? Scope { get; init; }
    public ImmutableDictionary<StyleToken, StyleValue>? Overrides { get; init; }
}

/// <summary>Placement-specific wording and choices for one selected field.</summary>
public sealed record PlacementCaption(string Placement, string Field, string? Text = null, bool Hidden = false, bool Locked = false);

/// <summary>A draft-local document. The server supplies the workspace and draft identity and authorizes its bindings.</summary>
public sealed record DraftDesignDocument(int Schema, string Root, DesignEntry[] Nodes, string[] Unplaced)
{
    private const int MaxKey = 100;
    private static readonly DesignLimits Limits = new();

    // Records the applied template version for the owner gallery. Rendering uses the design tree.
    public StudioVersion? Template { get; init; }
    public ThemeKey? Theme { get; init; }
    public ImmutableDictionary<StyleToken, StyleValue>? Overrides { get; init; }
    public ImmutableDictionary<StyleToken, StyleValue>? PageOverrides { get; init; }
    public PlacementCaption[] Captions { get; init; } = [];

    public DesignTree? ToTree(DraftId draft)
    {
        if (Schema != 1 || !Key(Root) || Nodes is not { Length: > 0 } || Nodes.Length > Limits.Nodes ||
            Unplaced is null || Unplaced.Length > Nodes.Length || !Unplaced.All(Key) ||
            Template is { } template && (!Key(template.Id) || template.Version <= 0) ||
            Captions is null || Captions.Length > Limits.Nodes || !Captions.All(ValidCaption) ||
            Captions.Select(caption => (caption.Placement, caption.Field)).Distinct().Count() != Captions.Length)
            return null;

        var nodes = ImmutableDictionary.CreateBuilder<NodeId, DesignNode>();
        foreach (var entry in Nodes)
        {
            if (entry is null || !Key(entry.Id) || !Key(entry.Component) || entry.ComponentVersion <= 0 ||
                entry.Children is null || entry.Children.Length > Limits.Nodes ||
                entry.Children.Any(child => child is null || !Key(child.Node) ||
                    child.Slot is { } slot && !Enum.IsDefined(slot)) ||
                entry.Placement is { } placement && !Key(placement) || entry.Item == Guid.Empty ||
                entry.Fields is { } fields && (fields.Count > 32 || fields.Any(field => !Key(field.Key) || !Key(field.Value))))
                return null;
            if (!nodes.TryAdd(new(draft, entry.Id), new(new ComponentKey(entry.Component, entry.ComponentVersion))
            {
                Children = [.. entry.Children.Select(child => new DesignEdge(new(draft, child.Node), child.Slot))],
                Item = entry.Item is { } item ? new(draft, item.ToString()) : null,
                Placement = entry.Placement is { } key ? new(draft, key) : null,
                Fields = entry.Fields?.ToImmutableDictionary(field => field.Key, field => new FieldKey(field.Value)) ??
                    ImmutableDictionary<string, FieldKey>.Empty,
                LinkKey = entry.LinkKey,
                Variant = entry.Variant,
                SectionDefault = entry.SectionDefault,
                LabelKey = entry.LabelKey,
                ColumnWeight = entry.ColumnWeight,
                Scope = entry.Scope,
                Overrides = entry.Overrides ?? ImmutableDictionary<StyleToken, StyleValue>.Empty
            })) return null;
        }
        return new(draft, new(draft, Root), nodes.ToImmutable())
        {
            Schema = Schema,
            Unplaced = [.. Unplaced.Select(id => new NodeId(draft, id))],
            Theme = Theme,
            Overrides = Overrides ?? ImmutableDictionary<StyleToken, StyleValue>.Empty,
            PageOverrides = PageOverrides ?? ImmutableDictionary<StyleToken, StyleValue>.Empty
        };
    }

    private static bool Key(string? value) => value is { Length: > 0 and <= MaxKey } &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    private static bool ValidCaption(PlacementCaption? caption) =>
        caption is not null && Key(caption.Placement) && Key(caption.Field) &&
        (caption.Text is null || caption.Text is { Length: > 0 and <= 16000 } && !caption.Text.Contains('\0'));
}

public sealed record SaveDraftDesign(Guid RequestId, int ExpectedVersion, DraftDesignDocument Design);
public sealed record DraftDesignVersion(Guid Draft, int DraftVersion, int Version);
public sealed record DraftDesignResult(DraftDesignVersion? Saved, string? Error);
public sealed record DraftDesignSnapshot(DraftDesignVersion Reference, DraftDesignDocument Design);

public interface IDraftDesigns
{
    Task<DraftDesignSnapshot?> ReadDesignAsync(Owner owner, Guid id, int? version, CancellationToken token);
    Task<DraftDesignResult> SaveDesignAsync(Owner owner, Guid id, SaveDraftDesign request, CancellationToken token);
}
