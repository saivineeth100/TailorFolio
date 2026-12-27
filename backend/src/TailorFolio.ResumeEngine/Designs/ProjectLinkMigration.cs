using System.Collections.Immutable;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.ResumeEngine.Designs;

public sealed record ComponentUpgrade(string Node, ComponentKey From, ComponentKey To, string? AddedLink);

/// <summary>Makes implicit project links explicit while retaining the selected field and its display order.</summary>
public static class ProjectLinkMigration
{
    /// <summary>Upgrades a validated source tree using only the fields selected in its design inputs.</summary>
    public static (DesignTree Tree, ComponentUpgrade[] Changes) Apply(DesignTree tree, DesignInputs inputs)
    {
        var nodes = tree.Nodes.ToBuilder();
        var changes = new List<ComponentUpgrade>();
        var nextLink = 0;
        foreach (var (id, node) in tree.Nodes.OrderBy(pair => pair.Key.Value, StringComparer.Ordinal))
        {
            if (node.Component != RecordComponents.Project || node.Item is not { } item ||
                !inputs.Items.TryGetValue(item, out var selection)) continue;

            var children = node.Children;
            NodeId? link = null;
            if (selection.Links.Contains("links") && !children.Any(edge => BindsLinks(tree.Nodes, edge.Node)))
            {
                do { link = new(tree.Draft, $"migration-link-{++nextLink}"); } while (nodes.ContainsKey(link));
                nodes.Add(link, new(DesignGrammar.InlineProjectLink) { LinkKey = "links" });
                children = children.Add(new(link, DesignSlot.Links));
            }
            nodes[id] = node with { Component = RecordComponents.ProjectWithExplicitLinks, Children = children };
            changes.Add(new(id.Value, node.Component, RecordComponents.ProjectWithExplicitLinks, link?.Value));
        }
        return changes.Count == 0 ? (tree, []) : (tree with { Nodes = nodes.ToImmutable() }, [.. changes]);
    }

    private static bool BindsLinks(ImmutableDictionary<NodeId, DesignNode> nodes, NodeId id)
    {
        var node = nodes[id];
        while (node.Component.Id == "theme-provider")
            node = nodes[node.Children[0].Node];
        return node.Item is null && (node.LinkKey == "links" || node.Fields.Values.Contains(new("links")));
    }
}
