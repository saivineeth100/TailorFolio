using System.Collections.Immutable;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.ResumeEngine.UnitTests.Designs;

internal static class DesignFixture
{
    internal static readonly DraftId Draft = new("owner", "F1");
    internal static readonly DraftItemId Project = new(Draft, "P1");
    internal static readonly DraftItemId Employment = new(Draft, "role");
    internal static readonly DraftItemId Achievement = new(Draft, "A1");
    internal static readonly DraftItemId Certificate = new(Draft, "C1");
    internal static readonly DraftItemId About = new(Draft, "about");

    internal static DesignInputs Inputs => new()
    {
        Items = ImmutableDictionary<DraftItemId, DesignSelection>.Empty
            .Add(Project, Selection(RecordKind.Project, "name", "overview", "start") with { Links = ["demo", "repository"] })
            .Add(Employment, Selection(RecordKind.Employment, "title", "overview"))
            .Add(Achievement, Selection(RecordKind.Achievement, "text") with { Parent = Employment })
            .Add(Certificate, Selection(RecordKind.Certification, "credential", "description"))
            .Add(About, Selection(RecordKind.About, "summary"))
    };

    internal static NodeId Id(string value) => new(Draft, value);
    internal static PlacementId Placement(string value) => new(Draft, value);

    internal static DesignNode Node(string component, params string[] children) =>
        new(new ComponentKey(component, 1)) { Children = [.. children.Select(name => new DesignEdge(Id(name)))] };

    internal static DesignNode Record(string component, DraftItemId item, string placement, params string[] children) =>
        Node(component, children) with { Item = item, Placement = Placement(placement) };

    internal static DesignTree Tree(params (string Id, DesignNode Node)[] children) =>
        new(Draft, Id("doc"), children.ToImmutableDictionary(child => Id(child.Id), child => child.Node)
            .Add(Id("doc"), Node("document", "page"))
            .Add(Id("page"), Node("page-layout", "body"))
            .Add(Id("body"), Node("stack", children.Select(child => child.Id).ToArray())));

    internal static DesignTree Change(this DesignTree tree, string name, Func<DesignNode, DesignNode> edit) =>
        tree with { Nodes = tree.Nodes.SetItem(Id(name), edit(tree.Nodes[Id(name)])) };

    internal static DesignSelection Selection(RecordKind? kind, params string[] keys) =>
        new(kind, keys.Select(key => new FieldKey(key)).ToImmutableHashSet());

    internal static ImmutableDictionary<StyleToken, StyleValue> Tokens(params (StyleToken Token, StyleValue Value)[] tokens) =>
        tokens.ToImmutableDictionary(entry => entry.Token, entry => entry.Value);
}
