using TailorFolio.Domain.Resumes;

namespace TailorFolio.ResumeEngine.Designs;

internal static class TemplateStructure
{
    internal static (NodeId Page, DesignEdge Body) PageBody(ValidatedDesign design, NodeId root)
    {
        var page = Unwrap(design, design.Nodes[root].Children.Single().Node);
        return (page, design.Nodes[page].Children.Single(edge => edge.Slot == DesignSlot.Body));
    }

    internal static NodeId Unwrap(ValidatedDesign design, NodeId node)
    {
        while (design.Nodes[node].Component.Id == "theme-provider")
            node = design.Nodes[node].Children.Single().Node;
        return node;
    }
}
