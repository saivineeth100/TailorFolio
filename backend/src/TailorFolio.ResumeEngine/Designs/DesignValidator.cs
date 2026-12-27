using System.Collections.Immutable;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.ResumeEngine.Designs;

internal sealed class DesignValidator(DesignTree tree, DesignInputs inputs, DesignLimits limits)
{
    private const int MaxDepth = 64;
    private const int MaxNodes = 4096;
    private readonly HashSet<NodeId> visiting = [];
    private readonly ImmutableDictionary<NodeId, DesignNode>.Builder nodes = ImmutableDictionary.CreateBuilder<NodeId, DesignNode>();
    private readonly ImmutableArray<NodeId>.Builder activeOrder = ImmutableArray.CreateBuilder<NodeId>();
    private readonly ImmutableDictionary<PlacementId, NodeId>.Builder placements = ImmutableDictionary.CreateBuilder<PlacementId, NodeId>();
    private readonly ImmutableDictionary<LinkSlotId, NodeId>.Builder links = ImmutableDictionary.CreateBuilder<LinkSlotId, NodeId>();
    private readonly ImmutableDictionary<NodeId, string>.Builder inheritedVariants = ImmutableDictionary.CreateBuilder<NodeId, string>();
    private int expandedNodes;

    private sealed record Context(DraftItemId Item, PlacementId Placement, DesignSelection Selection);

    internal (ValidatedDesign? Tree, DesignIssue? Issue) Validate()
    {
        if (tree.Schema != 1) return (null, Issue("DESIGN_SCHEMA", "Choose a supported design schema."));
        if (limits is not { Nodes: > 0 and <= MaxNodes, Depth: > 0 and <= MaxDepth } ||
            tree.Nodes.Count > limits.Nodes || tree.Unplaced.IsDefault || tree.Unplaced.Length > limits.Nodes)
            return (null, Limit());
        if (!tree.Nodes.TryGetValue(tree.Root, out var root) || DesignGrammar.Role(root.Component, inputs) != DesignRole.Document)
            return (null, Issue("DESIGN_ROOT", "Choose one document as the root.", tree.Root));

        var issue = Visit(tree.Root, 1, active: true, parent: null, sectionDefault: null, out _);
        if (issue is not null) return (null, issue);
        foreach (var unplaced in tree.Unplaced)
        {
            issue = Visit(unplaced, 1, active: false, parent: null, sectionDefault: null, out var role);
            if (issue is not null) return (null, issue);
            if (role == DesignRole.Page)
                return (null, Issue("ILLEGAL_SLOT", "Place the page under the document.", unplaced));
        }
        if (nodes.Count != tree.Nodes.Count)
        {
            var unreachable = tree.Nodes.Keys.Where(id => !nodes.ContainsKey(id))
                .OrderBy(id => id.Value, StringComparer.Ordinal).First();
            return (null, Issue("UNREACHABLE_NODE", "Place this node in the document or list it as unplaced.", unreachable));
        }
        return (new(nodes.ToImmutable(), activeOrder.ToImmutable(), placements.ToImmutable(), links.ToImmutable())
        {
            InheritedVariants = inheritedVariants.ToImmutable()
        }, null);
    }

    private DesignIssue? Visit(NodeId id, int depth, bool active, Context? parent,
        RecordStyleDefault? sectionDefault, out DesignRole effectiveRole)
    {
        effectiveRole = default;
        if (depth > limits.Depth || ++expandedNodes > limits.Nodes) return Limit(id);
        if (id.Draft != tree.Draft || !tree.Nodes.TryGetValue(id, out var node))
            return Issue("MISSING_NODE", "Choose a node belonging to this draft.", id);
        if (!visiting.Add(id)) return Issue("TEMPLATE_CYCLE", "Remove the edge back to this node.", id);
        if (nodes.ContainsKey(id)) return Issue("SHARED_NODE", "Give each use its own node.", id);
        if (DesignGrammar.Role(node.Component, inputs) is not { } role)
            return Issue("COMPONENT_UNAVAILABLE", "Choose an authorized component version.", id);
        if (role == DesignRole.Document && id != tree.Root)
            return Issue("DESIGN_ROOT", "Use the active document as the only document node.", id);
        if (node.Scope is not null && role != DesignRole.Theme ||
            node.LabelKey is { } label && (role != DesignRole.Section || !IsKey(label)) ||
            node.ColumnWeight is { } weight && (role is not (DesignRole.Column or DesignRole.Sidebar) ||
                weight is < 1 or > DesignGrammar.MaxColumnWeight) ||
            node.LinkKey is not null && role != DesignRole.Link || node.Children.IsDefault)
            return Issue("INVALID_NODE_SETTING", "Use settings declared by this component.", id);

        if (node.SectionDefault is { } declared && (role != DesignRole.Section ||
            declared.Component is null || declared.Variant is null || !DesignGrammar.AllowsVariant(declared.Component, declared.Variant)))
            return Issue("UNSUPPORTED_SECTION_STYLE", "Choose a supported section style.", id);
        if (role == DesignRole.Section) sectionDefault = node.SectionDefault;
        if (role == DesignRole.Record && sectionDefault is { } inherited && inherited.Component.Id == node.Component.Id &&
            DesignGrammar.AllowsVariant(node.Component, inherited.Variant))
            inheritedVariants.Add(id, inherited.Variant);

        var custom = role == DesignRole.Record && RecordComponents.FindKind(node.Component) is null
            ? inputs.CustomComponents.GetValueOrDefault(node.Component) : null;
        var issue = ValidateContent(id, node, role, parent, custom, out var context);
        if (issue is not null) return issue;
        if (active) activeOrder.Add(id);
        var rules = DesignGrammar.Slots(role, context?.Selection.Kind, custom is not null);
        var counts = new int[rules.Length];
        var edges = ImmutableArray.CreateBuilder<DesignEdge>();
        effectiveRole = role;
        if (role == DesignRole.Theme && node.Children.Length != 1)
            return Issue("SLOT_CARDINALITY", "Wrap exactly one child in a theme provider.", id);

        foreach (var edge in node.Children)
        {
            issue = Visit(edge.Node, depth + 1, active, context, role == DesignRole.Record ? null : sectionDefault, out var child);
            if (issue is not null) return issue;
            if (nodes[edge.Node].Component == DesignGrammar.InlineProjectLink &&
                (RecordComponents.FindKind(node.Component) != RecordKind.Project || nodes[edge.Node].LinkKey != "links"))
                return Issue("ILLEGAL_SLOT", "Put inline project links directly under a project.", edge.Node);
            if (role == DesignRole.Theme && edge.Slot is null)
            {
                effectiveRole = child;
                edges.Add(edge);
                continue;
            }
            var slot = FindSlot(rules, edge.Slot, child);
            if (slot < 0) return Issue("ILLEGAL_SLOT", "Place this component in a single compatible slot.", edge.Node);
            if (++counts[slot] > rules[slot].Max)
                return Issue("SLOT_CARDINALITY", "Remove the extra child from this slot.", edge.Node);
            edges.Add(edge with { Slot = rules[slot].Slot });
        }
        if (rules.Where((rule, index) => counts[index] < rule.Min).Any())
            return Issue("SLOT_CARDINALITY", "Add a child to the required slot.", id);
        visiting.Remove(id);
        nodes.Add(id, node with { Children = edges.ToImmutable() });
        return null;
    }

    private DesignIssue? ValidateContent(NodeId id, DesignNode node, DesignRole role, Context? parent,
        CustomComponentDefinition? custom, out Context? context)
    {
        context = parent;
        if (node.Variant is not null && (role != DesignRole.Record || !DesignGrammar.AllowsVariant(node.Component, node.Variant)))
            return Issue("UNSUPPORTED_VARIANT", "Choose a supported record variant.", id);
        if (role is DesignRole.Record or DesignRole.Summary || node.Item is not null || node.Placement is not null)
        {
            if (role is not (DesignRole.Record or DesignRole.Summary or DesignRole.Primitive) ||
                node.Item is not { } item || item.Draft != tree.Draft ||
                node.Placement is not { } placement || placement.Draft != tree.Draft ||
                !inputs.Items.TryGetValue(item, out var selection))
                return Issue("SOURCE_UNAVAILABLE", "Choose an authorized draft item and placement.", id);

            var expectedKind = role == DesignRole.Summary
                ? RecordKind.About : custom?.RecordKind ?? RecordComponents.FindKind(node.Component);
            if (selection.Kind != expectedKind || !CompatibleParent(role, parent, item, selection))
                return Issue("INCOMPATIBLE_RECORD", "Select a matching record with the required relationship.", id);
            if (!placements.TryAdd(placement, id))
                return Issue("DUPLICATE_PLACEMENT", "Give each use its own placement.", id);
            context = new(item, placement, selection);
        }

        if (custom is not null)
        {
            expandedNodes += custom.Blocks.Count;
            if (expandedNodes > limits.Nodes) return Limit(id);
            if (context is not { } owner || custom.Blocks.SelectMany(block => block.Slots.Values)
                .Any(binding => !owner.Selection.Fields.Contains(binding.Field)))
                return Issue("SOURCE_UNAVAILABLE", "Select the fields used by this custom component.", id);
        }
        if (role == DesignRole.Link)
        {
            if (context is null || node.LinkKey is not { } key || !IsKey(key) ||
                !context.Selection.Links.Contains(key))
                return Issue("LINK_UNAVAILABLE", "Choose a selected link on the enclosing placement.", id);
            if (!links.TryAdd(new(context.Placement, key), id))
                return Issue("DUPLICATE_LINK", "Give each link in this placement a distinct key.", id);
        }
        return ValidateFields(id, node, role, context?.Selection);
    }

    private static bool CompatibleParent(DesignRole role, Context? parent, DraftItemId item, DesignSelection selection)
    {
        if (parent is null) return true;
        if (role == DesignRole.Summary) return parent.Item == item && parent.Selection.Kind == RecordKind.About;
        return role == DesignRole.Record && selection.Parent == parent.Item &&
            selection.Kind is { } child && parent.Selection.Kind is { } kind && ProfileRules.AllowsParent(child, kind);
    }

    private static DesignIssue? ValidateFields(NodeId id, DesignNode node, DesignRole role, DesignSelection? selection)
    {
        if (role == DesignRole.Summary)
        {
            var summary = new FieldKey("summary");
            return node.Fields.Count == 0 && selection?.Fields.Contains(summary) == true
                ? null : Issue("SOURCE_KEY_MISMATCH", "A summary requires its selected summary field.", id);
        }
        var rules = BuiltIns.FindSlots(node.Component) ?? [];
        if (role == DesignRole.Link) rules = rules.Where(slot => slot.Name != "destination").ToArray();
        var bound = 0;
        foreach (var rule in rules)
        {
            if (!node.Fields.TryGetValue(rule.Name, out var field))
            {
                if (rule.Required) return Issue("SOURCE_KEY_MISMATCH", "Bind the required field slot.", id);
                continue;
            }
            if (selection is null || !selection.Fields.Contains(field) ||
                !BuiltIns.AcceptsField(selection.Kind, rule.Kind, field.Value))
                return Issue("SOURCE_KEY_MISMATCH", "Use a compatible selected field on this item.", id);
            bound++;
        }
        return bound == node.Fields.Count ? null : Issue("SOURCE_KEY_MISMATCH", "Use declared field slots.", id);
    }

    private static int FindSlot(SlotRule[] rules, DesignSlot? requested, DesignRole child)
    {
        var match = -1;
        for (var index = 0; index < rules.Length; index++)
        {
            if ((rules[index].Roles & child) == 0 || requested is not null && rules[index].Slot != requested)
                continue;
            if (match >= 0) return -1;
            match = index;
        }
        return match;
    }

    private static bool IsKey(string key) => key.Length is > 0 and <= 80 &&
        key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    private static DesignIssue Limit(NodeId? id = null) =>
        Issue("DESIGN_LIMIT", "Reduce the design depth or number of expanded nodes.", id);

    private static DesignIssue Issue(string code, string message, NodeId? node = null) => new(code, message, node);
}
