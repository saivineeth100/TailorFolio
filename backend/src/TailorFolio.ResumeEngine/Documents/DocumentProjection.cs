using System.Collections.Immutable;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Catalog;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.ResumeEngine.Documents;

internal sealed partial class DocumentProjection(DocumentSnapshot snapshot, ResolvedDesign design, DocumentAudience audience,
    ImmutableHashSet<DraftFieldId>? allowed = null)
{
    private readonly ILookup<DraftItemId, DocumentField> items = snapshot.Fields.ToLookup(field => field.Target.Item);
    private readonly Dictionary<DraftFieldId, DocumentField> fields = snapshot.Fields.ToDictionary(field => field.Target);
    private readonly Dictionary<(PlacementId, FieldKey), DocumentCaption> captions =
        snapshot.Captions.ToDictionary(caption => (caption.Placement, caption.Field));
    private readonly List<DocumentDestination> destinations = [];
    private readonly Dictionary<NodeId, ImmutableDictionary<StyleToken, StyleValue>> styles = [];
    private int fragments;

    private sealed record Placement(DraftItemId Item, PlacementId Id);
    private sealed record Wording(DocumentField Field, string Text, bool Locked);

    internal List<DocumentReference> References { get; } = [];
    internal List<DocumentDiagnostic> Diagnostics { get; } = [];
    internal bool Partial { get; private set; }

    internal DocumentContent Build()
    {
        if (audience == DocumentAudience.Owner)
            foreach (var root in snapshot.Tree.Unplaced.Where(HasVisibleSelection)) AddDiagnostic("SLOT_UNPLACED", root);

        var rootNode = Visit(snapshot.Tree.Root, null, 2) ?? Element(snapshot.Tree.Root, SemanticRole.Document);
        return new(rootNode, design.Page.ToImmutableDictionary(token => token.Key, token => token.Value.Value), [.. destinations]);
    }

    private bool HasVisibleSelection(NodeId node)
    {
        var entry = design.Tree.Nodes[node];
        return (entry.Item is { } item && items[item].Any(field =>
                !field.Hidden && field.Text is not null &&
                (entry.Placement is not { } placement || captions.GetValueOrDefault((placement, field.Target.Key))?.Hidden != true))) ||
            entry.Children.Any(child => HasVisibleSelection(child.Node));
    }

    private SemanticElement? Visit(NodeId id, Placement? parent, int level)
    {
        var node = design.Tree.Nodes[id];
        var placement = node.Item is { } item && node.Placement is { } place ? new(item, place) : parent;
        var role = DesignGrammar.Role(node.Component, snapshot.Design);
        if (role == DesignRole.Record && placement is not null)
            return Record(id, node, placement, level);
        if (role == DesignRole.Summary && placement is not null)
            return TextElement(id, placement, SemanticRole.Text, Read(id, placement, new("summary")));
        if (role == DesignRole.Link && placement is not null && node.LinkKey is { } linkKey)
            return Links(id, placement, new(linkKey), node.Fields.GetValueOrDefault("label"), linkKey, allowList: true);
        if (role == DesignRole.Primitive)
            return Primitive(id, placement, node.Component, node.Fields, level);

        var children = Children(node, placement, role == DesignRole.Section ? Math.Min(level + 1, 6) : level);
        if (role == DesignRole.Section && !children.IsEmpty && SectionLabel(node.LabelKey) is { } heading)
            children = children.Insert(0, Element(id, SemanticRole.Heading) with { Text = heading, Level = level });
        if (children.IsEmpty && role is not DesignRole.Document) return null;
        var semanticRole = role switch
        {
            DesignRole.Document => SemanticRole.Document,
            DesignRole.Page => SemanticRole.Page,
            DesignRole.Header => SemanticRole.Header,
            DesignRole.Footer => SemanticRole.Footer,
            DesignRole.Section => SemanticRole.Section,
            DesignRole.Columns => SemanticRole.Columns,
            DesignRole.Column => SemanticRole.Column,
            DesignRole.Sidebar => SemanticRole.Sidebar,
            _ => SemanticRole.Group
        };
        return Element(id, semanticRole) with { Children = children, Weight = node.ColumnWeight };
    }

    private ImmutableArray<SemanticElement> Children(DesignNode node, Placement? placement, int level) =>
        TrimSpacers(node.Children.Select(child => Visit(child.Node, placement, level)));

    private static ImmutableArray<SemanticElement> TrimSpacers(IEnumerable<SemanticElement?> elements)
    {
        var visible = ImmutableArray.CreateBuilder<SemanticElement>();
        SemanticElement? separator = null;
        foreach (var element in elements.OfType<SemanticElement>())
        {
            if (element.Role == SemanticRole.Space)
            {
                if (visible.Count > 0) separator ??= element;
                continue;
            }
            if (separator is not null) visible.Add(separator);
            visible.Add(element);
            separator = null;
        }
        return visible.ToImmutable();
    }

    private Wording? Read(NodeId node, Placement placement, FieldKey key)
    {
        if (key.Value is "notes" or "evidence" or "context") return null;
        var target = new DraftFieldId(placement.Item, key);
        var field = fields.GetValueOrDefault(target);
        var caption = captions.GetValueOrDefault((placement.Id, key));
        if (field is null || field.Hidden || caption?.Hidden == true) return null;
        if (field.Text is null)
        {
            AddDiagnostic("SOURCE_UNAVAILABLE", node, target);
            Partial = true;
            return null;
        }
        if (audience == DocumentAudience.Assistant && (field.ManualOnly || allowed?.Contains(target) != true) ||
            audience == DocumentAudience.Recipient && field.ManualOnly && allowed?.Contains(target) != true)
        {
            if (audience == DocumentAudience.Recipient) AddDiagnostic("RECIPIENT_APPROVAL_REQUIRED", node, target);
            Partial = true;
            return null;
        }
        if (field.SourceChanged) AddDiagnostic("SOURCE_CHANGED", node, target);
        var text = (field.AllowsCaption ? caption?.Text ?? field.Text : field.Text).Trim();
        return text.Length == 0 ? null : new(field, text, field.Locked || caption?.Locked == true);
    }

    private SemanticElement Element(NodeId node, SemanticRole role, Placement? placement = null, Wording? wording = null)
    {
        var handle = $"fragment-{++fragments}";
        if (!styles.TryGetValue(node, out var style))
        {
            style = design.Styles[node].Tokens.ToImmutableDictionary(token => token.Key, token => token.Value.Value);
            styles.Add(node, style);
        }
        if (audience != DocumentAudience.Assistant && role != SemanticRole.Space && placement is not null)
            References.Add(new(handle, node, placement?.Id, wording?.Field.Target, wording?.Field.Binding?.Source, wording?.Locked == true));
        return new(handle, role) { Style = style };
    }

    private SemanticElement? TextElement(NodeId node, Placement placement, SemanticRole role, Wording? wording) =>
        wording is null ? null : Element(node, role, placement, wording) with
        {
            Text = wording.Text,
            KeepWithNext = role == SemanticRole.Text && wording.Field.Target.Key.Value == "employer"
        };

    private void AddDiagnostic(string code, NodeId node, DraftFieldId? field = null)
    {
        if (audience != DocumentAudience.Assistant) Diagnostics.Add(new(code, node, field));
    }

    // Label keys on the private design can be owner-authored. Only registered labels cross the output boundary.
    private static string? SectionLabel(string? key) => key switch
    {
        "about" or "summary" => "Summary",
        "contact" or "contacts" => "Contact",
        "employment" or "experience" => "Experience",
        "education" => "Education",
        "course" or "courses" => "Courses",
        "project" or "projects" => "Projects",
        "highlights" => "Highlights",
        "certification" or "certificates" or "credentials" => "Certifications",
        "language" or "languages" => "Languages",
        "skills" or "skill" => "Skills",
        "license" or "licenses" => "Licenses",
        "award" or "awards" => "Awards",
        "publication" or "publications" => "Publications",
        "volunteering" => "Volunteering",
        "achievement" => "Achievements",
        "contribution" => "Contributions",
        _ => null
    };
}
