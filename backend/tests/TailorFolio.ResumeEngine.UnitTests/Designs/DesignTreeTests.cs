using System.Collections.Immutable;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Catalog;
using TailorFolio.ResumeEngine.Designs;
using static TailorFolio.ResumeEngine.UnitTests.Designs.DesignFixture;

namespace TailorFolio.ResumeEngine.UnitTests.Designs;

public sealed class DesignTreeTests
{
    [Fact]
    public void RebuildsOrderedSlotsAndKeepsRepeatedPlacementsAndUnplacedContent()
    {
        var tree = Tree(("intro", Record("about-record", About, "about-main", "summary")),
            ("summary", Record("summary-block", About, "summary-main")),
            ("role", Record("employment-record", Employment, "role-main", "achievement")),
            ("achievement", Record("achievement-record", Achievement, "achievement-main")),
            ("project", Record("project-record", Project, "project-main", "demo", "repo") with { Variant = "compact" }),
            ("demo", Node("link") with { LinkKey = "demo" }),
            ("repo", Node("link") with { LinkKey = "repository" }),
            ("highlight", Record("project-record", Project, "project-highlight", "demo-again")),
            ("demo-again", Node("link") with { LinkKey = "demo" }),
            ("certificate", Record("certification-record", Certificate, "cert-main")))
            .Change("body", _ => Node("stack", "intro", "role", "project", "highlight"));
        tree = tree with { Unplaced = [Id("certificate")] };

        var result = DesignResolver.Resolve(tree, Inputs);
        Assert.Null(result.Issue);
        var plan = Assert.IsType<ResolvedDesign>(result.Design).Tree;
        Assert.Equal(["doc", "page", "body", "intro", "summary", "role", "achievement",
            "project", "demo", "repo", "highlight", "demo-again"], plan.ActiveOrder.Select(id => id.Value));
        Assert.Equal(DesignSlot.Body, Assert.Single(plan.Nodes[Id("page")].Children).Slot);
        Assert.Equal(DesignSlot.Summary, Assert.Single(plan.Nodes[Id("intro")].Children).Slot);
        Assert.Equal(DesignSlot.Records, Assert.Single(plan.Nodes[Id("role")].Children).Slot);
        Assert.All(plan.Nodes[Id("project")].Children, edge => Assert.Equal(DesignSlot.Links, edge.Slot));
        Assert.Equal(Id("certificate"), plan.Placements[Placement("cert-main")]);
        Assert.Equal(Id("demo"), plan.Links[new(Placement("project-main"), "demo")]);
        Assert.Equal(Id("demo-again"), plan.Links[new(Placement("project-highlight"), "demo")]);
    }

    [Fact]
    public void ValidatesRequiredSlotsEvenBehindAThemeProvider()
    {
        var tree = Tree(("scope", Node("theme-provider", "column")), ("column", Node("column")))
            .Change("body", _ => Node("stack", "scope"));
        AssertIssue(tree, "ILLEGAL_SLOT", "scope");
        AssertIssue(tree.Change("page", _ => Node("page-layout")), "SLOT_CARDINALITY", "page");
        AssertIssue(tree.Change("scope", _ => Node("theme-provider", "scope")), "TEMPLATE_CYCLE", "scope");
        AssertIssue(tree.Change("scope", _ => Node("theme-provider", "column", "body")), "SLOT_CARDINALITY", "scope");
    }

    [Fact]
    public void RejectsCyclesSharedNodesMissingAndOutOfScopeReferences()
    {
        var tree = Tree(("one", Node("stack")));
        AssertIssue(tree.Change("one", _ => Node("stack", "body")), "TEMPLATE_CYCLE", "body");
        AssertIssue(tree.Change("body", _ => Node("stack", "one", "one")), "SHARED_NODE", "one");
        AssertIssue(tree with { Unplaced = [Id("one")] }, "SHARED_NODE", "one");
        AssertIssue(tree.Change("body", _ => Node("stack", "missing")), "MISSING_NODE", "missing");
        AssertIssue(tree.Change("body", _ => Node("stack")), "UNREACHABLE_NODE", "one");
        var other = new NodeId(new DraftId("different-owner", "F1"), "one");
        var outside = tree.Change("body", node => node with { Children = [new(other)] });
        AssertIssue(outside, "MISSING_NODE", "one");
        AssertIssue(tree.Change("one", _ => Node("document", "page")), "DESIGN_ROOT", "one");
        AssertIssue(tree.Change("one", _ => new(new ComponentKey("stack", 2))), "COMPONENT_UNAVAILABLE", "one");
    }

    [Fact]
    public void RequiresCompatibleRecordAndFieldIdentitiesIncludingOriginalText()
    {
        var field = Node("text") with { Fields = ImmutableDictionary<string, FieldKey>.Empty.Add("text", new("overview")) };
        var tree = Tree(("project", Record("project-record", Project, "main", "text")), ("text", field))
            .Change("body", _ => Node("stack", "project"));
        Assert.Null(DesignResolver.Resolve(tree, Inputs).Issue);
        AssertIssue(tree.Change("project", node => node with { Item = Certificate }), "INCOMPATIBLE_RECORD", "project");
        AssertIssue(tree.Change("text", node => node with { Fields = node.Fields.SetItem("text", new("description")) }),
            "SOURCE_KEY_MISMATCH", "text");
        AssertIssue(tree.Change("text", node => node with { Item = Employment, Placement = Placement("external") }),
            "INCOMPATIBLE_RECORD", "text");
        AssertIssue(tree.Change("project", node => node with { Variant = "highlights" }), "UNSUPPORTED_VARIANT", "project");

        var original = new DraftItemId(Draft, "original");
        var originalText = field with { Item = original, Placement = Placement("original"), Fields = field.Fields.SetItem("text", new("text")) };
        Assert.NotNull(DesignResolver.Resolve(Tree(("original", originalText)),
            Inputs with { Items = Inputs.Items.Add(original, Selection(null, "text")) }).Design);
    }

    [Fact]
    public void DeniesUnrelatedNestedRecordsAndDuplicatePlacementAndLinkKeys()
    {
        var tree = Tree(("project", Record("project-record", Project, "main", "demo")),
            ("demo", Node("link") with { LinkKey = "demo" }),
            ("other", Record("project-record", Project, "second")),
            ("achievement", Record("achievement-record", Achievement, "achievement-main")))
            .Change("body", _ => Node("stack", "project", "other", "achievement"));

        AssertIssue(tree.Change("other", node => node with { Placement = Placement("main") }), "DUPLICATE_PLACEMENT", "other");
        AssertIssue(tree.Change("demo", node => node with { LinkKey = "unselected" }), "LINK_UNAVAILABLE", "demo");
        var sameLink = tree.Change("project", node => node with { Children = [.. node.Children, new(Id("demo-two"))] });
        sameLink = sameLink with { Nodes = sameLink.Nodes.Add(Id("demo-two"), sameLink.Nodes[Id("demo")]) };
        AssertIssue(sameLink, "DUPLICATE_LINK", "demo-two");
        var related = tree.Change("body", _ => Node("stack", "project", "other"))
            .Change("project", node => node with { Children = [.. node.Children, new(Id("achievement"))] });
        AssertIssue(related, "INCOMPATIBLE_RECORD", "achievement");
    }

    [Fact]
    public void VerifiesAuthorizedCustomVersionsAndBoundsExpandedWork()
    {
        var key = new ComponentKey("owner-highlight", 3);
        var recipe = Assert.IsType<CustomComponentDefinition>(CustomComponentDefinition.Read("""
            {"schemaVersion":1,"name":"Highlight","recordKind":"project","blocks":[
                {"id":"text","version":1,"slots":{"text":{"field":"overview"}}}]}
            """));
        var inputs = Inputs with { CustomComponents = Inputs.CustomComponents.Add(key, recipe) };
        var tree = Tree(("highlight", Record("project-record", Project, "main") with { Component = key }));
        Assert.NotNull(DesignResolver.Resolve(tree, inputs).Design);
        AssertIssue(tree.Change("highlight", node => node with { Variant = "compact" }),
            "UNSUPPORTED_VARIANT", "highlight", inputs);
        AssertIssue(tree, "COMPONENT_UNAVAILABLE", "highlight");
        AssertIssue(tree, "SOURCE_UNAVAILABLE", "highlight", inputs with
        {
            Items = inputs.Items.SetItem(Project, Selection(RecordKind.Project, "name"))
        });
        Assert.Equal("DESIGN_LIMIT", DesignResolver.Resolve(tree, inputs, new(Nodes: 4)).Issue?.Code);
        Assert.Equal("DESIGN_LIMIT", DesignResolver.Resolve(tree, inputs, new(Depth: 3)).Issue?.Code);
    }

    private static void AssertIssue(DesignTree tree, string code, string node, DesignInputs? inputs = null)
    {
        var result = DesignResolver.Resolve(tree, inputs ?? Inputs);
        Assert.Null(result.Design);
        var issue = Assert.IsType<DesignIssue>(result.Issue);
        Assert.Equal(code, issue.Code);
        Assert.Equal(node, issue.Node?.Value);
    }
}
