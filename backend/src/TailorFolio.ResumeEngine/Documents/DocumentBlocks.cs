using System.Collections.Immutable;
using System.Globalization;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Catalog;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.ResumeEngine.Documents;

internal sealed partial class DocumentProjection
{
    private SemanticElement? Record(NodeId id, DesignNode node, Placement placement, int level)
    {
        if (snapshot.Design.CustomComponents.TryGetValue(node.Component, out var custom) &&
            RecordComponents.FindKind(node.Component) is null)
        {
            var blocks = TrimSpacers(custom.Blocks.Select((block, index) => Primitive(id, placement, block.Key,
                block.Slots.ToDictionary(slot => slot.Key, slot => slot.Value.Field),
                level, $"block-{index + 1}")));
            return blocks.IsEmpty ? null : Element(id, SemanticRole.Article, placement) with { Children = blocks };
        }

        var kind = snapshot.Design.Items[placement.Item].Kind;
        var titleKey = TitleKey(kind);
        var explicitFields = ExplicitFields(node);
        var title = titleKey is null || explicitFields.Contains(new(titleKey))
            ? null : Read(id, placement, new(titleKey));
        var inlineLink = kind == RecordKind.Project ? node.Children.Select(edge => edge.Node)
            .FirstOrDefault(child => design.Tree.Nodes[child].Component == DesignGrammar.InlineProjectLink) : null;
        var content = ImmutableArray.CreateBuilder<SemanticElement>();
        foreach (var candidate in items[placement.Item])
        {
            var key = candidate.Target.Key;
            if (inlineLink is not null && key.Value == "links")
            {
                var link = Visit(inlineLink, placement, level);
                if (link is not null) content.Add(link);
                continue;
            }
            if (key.Value == titleKey || explicitFields.Contains(key) || key.Value is "context" or "caption" ||
                kind == RecordKind.About && key.Value == "summary") continue;
            var child = RecordField(id, placement, kind, key);
            if (child is not null) content.Add(child);
        }
        var childLevel = Math.Min(level + 1, 6);
        content.AddRange(inlineLink is null ? Children(node, placement, childLevel) :
            TrimSpacers(node.Children.Where(edge => edge.Node != inlineLink).Select(edge => Visit(edge.Node, placement, childLevel))));
        if (content.Count == 0 && (title is null || kind == RecordKind.Contact)) return null;
        if (audience == DocumentAudience.Owner && titleKey is not null && title is null && RequiresTitle(kind))
        {
            var target = new DraftFieldId(placement.Item, new(titleKey));
            if (!explicitFields.Contains(target.Key) && fields.GetValueOrDefault(target)?.Hidden != true &&
                captions.GetValueOrDefault((placement.Id, target.Key))?.Hidden != true)
                AddDiagnostic("REQUIRED_FIELD_MISSING", id, target);
        }
        if (title is not null)
            content.Insert(0, Element(id, SemanticRole.Heading, placement, title) with
            {
                Text = title.Text,
                Level = kind == RecordKind.About ? 1 : level
            });
        return Element(id, SemanticRole.Article, placement) with { Children = content.ToImmutable(), Variant = node.Variant };
    }

    private HashSet<FieldKey> ExplicitFields(DesignNode record)
    {
        var result = new HashSet<FieldKey>();
        foreach (var edge in record.Children)
        {
            var node = design.Tree.Nodes[edge.Node];
            while (node.Component.Id == "theme-provider")
                node = design.Tree.Nodes[node.Children[0].Node];
            if (node.Item is not null) continue;
            result.UnionWith(node.Fields.Values);
            if (node.LinkKey is { } key) result.Add(new(key));
        }
        return result;
    }

    private SemanticElement? RecordField(NodeId node, Placement placement, RecordKind? kind, FieldKey key)
    {
        if (BuiltIns.AcceptsField(kind, ComponentSlotKind.Link, key.Value))
            return Links(node, placement, key, null, key.Value, allowList: key.Value is "links" or "social");

        var wording = Read(node, placement, key);
        if (wording is null) return null;
        return key.Value switch
        {
            "email" or "phone" => Contact(node, placement, key, wording),
            "start" or "end" or "issued" or "expiry" or "renewal" or "lastUsed" => DateElement(node, placement, wording),
            "ongoing" or "nonExpiring" => wording.Text == "true" ? Element(node, SemanticRole.Detail, placement, wording) with
            {
                Text = key.Value == "ongoing" ? "Ongoing" : "Does not expire"
            } : null,
            _ when BuiltIns.AcceptsField(kind, ComponentSlotKind.Lines, key.Value) => Lines(node, placement, wording),
            _ when wording.Field.Label is { } label => Element(node, SemanticRole.Detail, placement) with
            {
                Children = [Element(node, SemanticRole.Label, placement, wording) with { Text = label },
                    Element(node, SemanticRole.Text, placement, wording) with { Text = wording.Text }]
            },
            _ => TextElement(node, placement, SemanticRole.Text, wording)
        };
    }

    private SemanticElement? Primitive(NodeId node, Placement? placement, ComponentKey component,
        IReadOnlyDictionary<string, FieldKey> bindings, int level, string? linkSlot = null)
    {
        if (component.Id == "spacer") return Element(node, SemanticRole.Space, placement);
        if (placement is null) return null;
        Wording? Value(string slot) => bindings.TryGetValue(slot, out var key) ? Read(node, placement, key) : null;
        switch (component.Id)
        {
            case "heading":
                return TextElement(node, placement, SemanticRole.Heading, Value("text")) is { } heading
                    ? heading with { Level = level } : null;
            case "text":
                return TextElement(node, placement, SemanticRole.Text, Value("text"));
            case "contact-item":
                var value = TextElement(node, placement, SemanticRole.Text, Value("value"));
                if (value is null) return null;
                var label = TextElement(node, placement, SemanticRole.Label, Value("label"));
                return Element(node, SemanticRole.Detail, placement) with { Children = label is null ? [value] : [label, value] };
            case "date-range":
                var start = DateElement(node, placement, Value("start"));
                var end = DateElement(node, placement, Value("end"));
                var dates = new[] { start, end }.OfType<SemanticElement>().ToImmutableArray();
                return dates.IsEmpty ? null : Element(node, SemanticRole.Group, placement) with { Children = dates };
            case "bullet-list":
                return Lines(node, placement, Value("items"));
            case "link" when bindings.TryGetValue("destination", out var destination):
                return Links(node, placement, destination, bindings.GetValueOrDefault("label"),
                    linkSlot ?? destination.Value, allowList: false);
            default:
                return null;
        }
    }

    private SemanticElement? Links(NodeId node, Placement placement, FieldKey key, FieldKey? labelKey, string slot, bool allowList)
    {
        var destination = Read(node, placement, key);
        if (destination is null) return null;
        var values = allowList ? destination.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) :
            [destination.Text];
        var label = labelKey is { } labelField ? Read(node, placement, labelField) : null;
        if (labelKey is not null && label is null) return null;
        var projectCaption = new FieldKey("caption");
        if (labelKey is null && values.Length == 1 && key.Value == "links" &&
            fields.ContainsKey(new(placement.Item, projectCaption)))
        {
            label = Read(node, placement, projectCaption);
            if (label is null) return null;
        }

        var links = ImmutableArray.CreateBuilder<SemanticElement>();
        for (var index = 0; index < values.Length; index++)
        {
            var url = DocumentDestinations.Web(values[index]);
            if (url is null)
            {
                AddDiagnostic("INVALID_DESTINATION", node, destination.Field.Target);
                continue;
            }
            var name = values.Length == 1 ? slot : $"{slot}/{index + 1}";
            links.Add(Link(node, placement, new(placement.Id, name), url, label?.Text ?? url, label ?? destination, destination));
        }
        return links.Count switch
        {
            0 => null,
            1 => links[0],
            _ => Element(node, SemanticRole.Group, placement) with { Children = links.ToImmutable() }
        };
    }

    private SemanticElement? Contact(NodeId node, Placement placement, FieldKey key, Wording wording)
    {
        var destination = key.Value == "email" ? DocumentDestinations.Email(wording.Text) : DocumentDestinations.Phone(wording.Text);
        if (destination is not null)
            return Link(node, placement, new(placement.Id, key.Value), destination, wording.Text, wording, wording);

        AddDiagnostic("INVALID_DESTINATION", node, wording.Field.Target);
        return null;
    }

    private SemanticElement Link(NodeId node, Placement placement, LinkSlotId slot, string destination, string label,
        Wording wording, Wording source)
    {
        var handle = $"link-{destinations.Count + 1}";
        destinations.Add(new(handle, destination));
        if (audience != DocumentAudience.Assistant)
            References.Add(new(handle, node, placement.Id, source.Field.Target, source.Field.Binding?.Source, source.Locked)
            { LinkSlot = slot });
        return Element(node, SemanticRole.Link, placement, wording) with { Text = label, Link = handle };
    }

    private SemanticElement? Lines(NodeId node, Placement placement, Wording? wording)
    {
        if (wording is null) return null;
        var lines = wording.Text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return lines.Length == 0 ? null : Element(node, SemanticRole.List, placement) with
        {
            Children = [.. lines.Select(line => Element(node, SemanticRole.ListItem, placement, wording) with { Text = line })]
        };
    }

    private SemanticElement? DateElement(NodeId node, Placement placement, Wording? wording)
    {
        if (wording is null) return null;
        var value = wording.Text;
        var iso = value.Length switch
        {
            4 => value + "-01-01",
            7 => value + "-01",
            _ => value
        };
        return DateOnly.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? TextElement(node, placement, SemanticRole.Date, wording) : null;
    }

    private static bool RequiresTitle(RecordKind? kind) => kind is RecordKind.Employment or RecordKind.Education or
        RecordKind.Course or RecordKind.Project or RecordKind.Skill or RecordKind.Language or RecordKind.Certification or
        RecordKind.License or RecordKind.Award or RecordKind.Publication;

    private static string? TitleKey(RecordKind? kind) => kind switch
    {
        RecordKind.About => "displayName",
        RecordKind.Contact or RecordKind.Skill or RecordKind.Language => "label",
        RecordKind.Employment or RecordKind.Course or RecordKind.Award or RecordKind.Publication or RecordKind.Custom => "title",
        RecordKind.Project => "name",
        RecordKind.Education or RecordKind.Certification or RecordKind.License => "credential",
        RecordKind.Volunteering => "role",
        _ => null
    };
}
