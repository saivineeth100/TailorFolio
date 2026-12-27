using System.Collections.Immutable;
using System.Text.Json.Serialization;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.ResumeEngine.Documents;

/// <summary>A single selected field from a consistent draft snapshot. Unavailable values carry no text.</summary>
public sealed record DocumentField(DraftFieldId Target, string? Text)
{
    public FieldBinding? Binding { get; init; }
    public string? Label { get; init; }
    public bool Hidden { get; init; }
    public bool Locked { get; init; }
    public bool ManualOnly { get; init; }
    public bool AllowsCaption { get; init; }
    public bool SourceChanged { get; init; }
}

public sealed record DocumentCaption(PlacementId Placement, FieldKey Field, string? Text, bool Hidden, bool Locked);

/// <summary>The host authorizes the snapshot and supplies accepted values, never a current profile as a fallback.</summary>
public sealed record DocumentSnapshot(DesignTree Tree, DesignInputs Design, ImmutableArray<DocumentField> Fields)
{
    public ImmutableArray<DocumentCaption> Captions { get; init; } = [];
}

[JsonConverter(typeof(JsonStringEnumConverter<SemanticRole>))]
public enum SemanticRole
{
    Document, Page, Header, Footer, Group, Section, Columns, Column, Sidebar, Article,
    Heading, Text, Detail, Label, List, ListItem, Date, Link, Space
}

/// <summary>Renderer input. Treat text as text. Link handles refer to the separate destination inventory.</summary>
public sealed record SemanticElement(string Handle, SemanticRole Role)
{
    public ImmutableArray<SemanticElement> Children { get; init; } = [];
    public string? Text { get; init; }
    public int? Level { get; init; }
    public int? Weight { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool KeepWithNext { get; init; }
    public string? Variant { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BlockPresentation? Presentation { get; init; }
    public string? Link { get; init; }
    public ImmutableDictionary<StyleToken, StyleValue> Style { get; init; } = ImmutableDictionary<StyleToken, StyleValue>.Empty;
}

public sealed record DocumentDestination(string Handle, string Destination);

public sealed record DocumentContent(SemanticElement Root, ImmutableDictionary<StyleToken, StyleValue> Page,
    ImmutableArray<DocumentDestination> Destinations);

/// <summary>Owner-only reverse mapping. A text fragment refers to at most one accepted field.</summary>
public sealed record DocumentReference(string Handle, NodeId Node, PlacementId? Placement,
    DraftFieldId? Field, SourceVersion? Source, bool Locked)
{
    public LinkSlotId? LinkSlot { get; init; }
}

public sealed record DocumentDiagnostic(string Code, NodeId? Node = null, DraftFieldId? Field = null);

/// <summary>Owner-only envelope. Send just Recipient to a recipient renderer.</summary>
public sealed record DocumentPreview(DocumentContent Owner, DocumentContent Recipient,
    ImmutableArray<DocumentReference> OwnerReferences, ImmutableArray<DocumentReference> RecipientOrigins,
    ImmutableArray<DocumentDiagnostic> Diagnostics);

public sealed record PreviewResult(DocumentPreview? Preview, DesignIssue? Issue);
public sealed record AssistantDocument(DocumentContent Content, bool Partial);
