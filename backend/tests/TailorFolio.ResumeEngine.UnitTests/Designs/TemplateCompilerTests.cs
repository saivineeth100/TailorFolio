using System.Collections.Immutable;
using System.Text.Json;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Catalog;
using TailorFolio.ResumeEngine.Designs;
using static TailorFolio.ResumeEngine.UnitTests.Designs.DesignFixture;

namespace TailorFolio.ResumeEngine.UnitTests.Designs;

public sealed class TemplateCompilerTests
{
    private static TemplateRecipe Preset(string id) =>
        Assert.Single(TemplatePresets.All, preset => preset.Id == id).Recipe;

    [Fact]
    public void TransfersSidebarStructureAndKeepsOnlyStudentSelectionsAndCaptions()
    {
        const string privateKey = "mira-northwind-tracking-key";
        var mira = Tree(("intro", Record("about-record", About, "mira-intro", "summary")),
            ("summary", Record("summary-block", About, "mira-summary")),
            ("work", Node("section", "employment") with { LabelKey = privateKey }),
            ("employment", Record("employment-record", Employment, "mira-role")),
            ("project", Record("project-record", Project, "mira-project", "link")),
            ("link", Node("link") with { LinkKey = privateKey }),
            ("certificate", Record("certification-record", Certificate, "mira-cert")),
            ("columns", Node("columns", "main", "side") with { Overrides = Tokens((StyleToken.ColumnGap, new StyleLength(7, StyleUnit.Mm))) }),
            ("main", Node("column", "work", "project") with { ColumnWeight = 2 }),
            ("side", Node("sidebar", "certificate")))
            .Change("body", _ => Node("stack", "intro", "columns")) with
        {
            PageOverrides = Tokens((StyleToken.Paper, new StylePaper(PaperSize.Letter)))
        };
        var miraInputs = Inputs with { Items = Inputs.Items.SetItem(Project, Inputs.Items[Project] with { Links = [privateKey] }) };
        var export = TemplateExporter.Export(mira, miraInputs, new());
        Assert.Null(export.Issue);
        var portable = Assert.IsType<TemplateRecipe>(export.Recipe);
        var json = JsonSerializer.Serialize(portable);
        Assert.DoesNotContain(privateKey, json, StringComparison.Ordinal);
        Assert.DoesNotContain("mira-", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"F1\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"owner\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"LinkKey\"", json, StringComparison.Ordinal);
        var recipe = Assert.IsType<TemplateRecipe>(JsonSerializer.Deserialize<TemplateRecipe>(json));
        Assert.Equal(TemplateLayout.Sidebar, recipe.Layout);
        Assert.Equal(2, recipe.Regions[0].Weight);
        Assert.Equal(new StyleLength(7, StyleUnit.Mm), recipe.LayoutOverrides[StyleToken.ColumnGap]);
        Assert.Equal(new StylePaper(PaperSize.Letter), recipe.PageOverrides[StyleToken.Paper]);

        var (student, project, degree, demo, studentInputs) = Student();
        var captions = new Dictionary<LinkSlotId, string> { [demo] = "Student's reviewed demo caption" };
        var plan = Applied(recipe, student, studentInputs);
        var result = Resolved(plan, studentInputs);
        Assert.Equal(new StylePaper(PaperSize.Letter), result.Page[StyleToken.Paper].Value);
        Assert.Equal(["document", "page-layout", "stack", "about-record", "summary-block", "stack", "section",
            "project-record", "link"], result.Tree.ActiveOrder.Select(id => result.Tree.Nodes[id].Component.Id));
        Assert.Equal(project, result.Tree.Nodes[result.Tree.Placements[demo.Placement]].Item);
        Assert.Equal("Student's reviewed demo caption", captions[Assert.Single(result.Tree.Links).Key]);
        Assert.All(result.Tree.Nodes.Keys, node => Assert.Equal(student.Draft, node.Draft));

        var needsPlacement = Assert.Single(plan.Review);
        Assert.Equal(TemplateReviewReason.NeedsPlacement, needsPlacement.Reason);
        Assert.Equal(degree, needsPlacement.Item);
        Assert.Contains(needsPlacement.Node, plan.Tree.Unplaced);
        var education = Assert.IsType<TemplateSection>(needsPlacement.SuggestedSection);
        Assert.Equal(RecordKind.Education, education.Kind);
        var repaired = recipe with
        {
            Regions = recipe.Regions.SetItem(0, recipe.Regions[0] with { Sections = recipe.Regions[0].Sections.Add(education) })
        };
        var afterReview = Applied(repaired, plan.Tree, studentInputs);
        Assert.Empty(afterReview.Review);
        Assert.Contains(Resolved(afterReview, studentInputs).Tree.ActiveOrder, id => afterReview.Tree.Nodes[id].Item == degree);
    }

    [Fact]
    public void GalleryOffersCurrentLayoutsButPreservesPinnedRecipes()
    {
        var impact = Assert.Single(TemplatePresets.All, preset => preset.Id == "impact-first");
        Assert.Equal(3, impact.Version);
        Assert.False(TemplatePresets.Find(impact.Id, 2)?.Recipe.IncludeText);
        Assert.Equal(TemplateLayout.Sidebar, impact.Recipe.Layout);
        Assert.Equal("timeline", impact.Recipe.Regions[0].Sections[1].Variant);
        Assert.Equal(TemplateLayout.SingleColumn, TemplatePresets.Find(impact.Id, 1)?.Recipe.Layout);
        Assert.Null(TemplatePresets.Find(impact.Id, 4));
        Assert.Equal("Credentials first", TemplatePresets.Find("credentials-first", 1)?.Name);
    }

    [Theory]
    [InlineData("single-column", "about-record,project-record,education-record,certification-record")]
    [InlineData("sequential-columns", "about-record,project-record,education-record,certification-record")]
    [InlineData("sidebar", "about-record,project-record,education-record,certification-record")]
    [InlineData("professional", "about-record,project-record,education-record,certification-record")]
    [InlineData("graduate", "about-record,education-record,project-record,certification-record")]
    [InlineData("technical-portfolio", "about-record,project-record,education-record,certification-record")]
    [InlineData("impact-first", "about-record,education-record,certification-record")]
    [InlineData("credentials-first", "about-record,certification-record,education-record")]
    [InlineData("research", "about-record,education-record,project-record")]
    public void CompilesPinnedPresetsInRegionOrder(string id, string readingOrder)
    {
        var recipe = Preset(id);
        var layout = recipe.Layout;
        var degree = new DraftItemId(Draft, "selected-degree");
        var current = Tree(("cert", Record("certification-record", Certificate, "cert")),
            ("degree", Record("education-record", degree, "degree")),
            ("project", Record("project-record", Project, "project")),
            ("intro", Record("about-record", About, "identity")));
        var inputs = Inputs with { Items = Inputs.Items.Add(degree, Selection(RecordKind.Education, "credential")) };

        var plan = Applied(recipe, current, inputs);
        var result = Resolved(plan, inputs).Tree;
        var active = result.ActiveOrder.Select(id => result.Nodes[id]).ToArray();
        Assert.Equal(readingOrder.Split(','), active.Where(node => node.Item is not null).Select(node => node.Component.Id));
        Assert.Equal(layout == TemplateLayout.SingleColumn ? 0 : 2, active.Count(node => node.ColumnWeight is not null));
        Assert.Equal(4 - readingOrder.Split(',').Length, plan.Review.Length);
        Assert.All(plan.Review, review => Assert.Equal(TemplateReviewReason.NeedsPlacement, review.Reason));
        Assert.Equal(layout == TemplateLayout.Sidebar, active.Any(node => node.Component.Id == "sidebar"));
        var portable = TemplateExporter.Export(plan.Tree, inputs, new()).Recipe;
        Assert.Equal(layout, Assert.IsType<TemplateRecipe>(portable).Layout);
        Assert.DoesNotContain(active, node => node.Component.Id == "employment-record");
    }

    [Fact]
    public void CurrentStartersKeepContactsAchievementsEducationAndManualText()
    {
        var degree = new DraftItemId(Draft, "degree");
        var contact = new DraftItemId(Draft, "contact");
        var manual = new DraftItemId(Draft, "text");
        var tree = Tree(("degree", Record("education-record", degree, "school")),
            ("contact", Record("contact-record", contact, "website")),
            ("achievement", Record("achievement-record", Achievement, "achievement")),
            ("text", Record("text", manual, "text") with
            {
                Fields = ImmutableDictionary<string, FieldKey>.Empty.Add("text", new("text"))
            }));
        var inputs = Inputs with
        {
            Items = Inputs.Items.Add(degree, Selection(RecordKind.Education, "credential"))
                .Add(contact, Selection(RecordKind.Contact, "website")).Add(manual, Selection(null, "text"))
        };
        foreach (var starter in TemplatePresets.All)
        {
            var plan = Applied(starter.Recipe, tree, inputs);
            Assert.Empty(plan.Review);
            Assert.Empty(plan.Tree.Unplaced);
            Assert.Equal(4, Resolved(plan, inputs).Tree.Placements.Count);
        }
        var original = Assert.IsType<TemplatePresets.Preset>(TemplatePresets.Find("sidebar", 1));
        Assert.Equal(4, Applied(original.Recipe, tree, inputs).Review.Length);
    }

    [Fact]
    public void RetainsBothCaptionChoicesWhenTwoPlacementsBecomeOne()
    {
        var current = Tree(("main", Node("section", "first") with { LabelKey = "projects" }),
            ("highlight", Node("section", "second") with { LabelKey = "highlights" }),
            ("first", Record("project-record", Project, "first", "demo-one")),
            ("second", Record("project-record", Project, "second", "demo-two")),
            ("demo-one", Node("link") with { LinkKey = "demo" }),
            ("demo-two", Node("link") with { LinkKey = "demo" }))
            .Change("body", _ => Node("stack", "main", "highlight"));
        var plan = Applied(Preset("single-column"), current, Inputs);
        var review = Assert.Single(plan.Review);
        Assert.Equal(TemplateReviewReason.ExtraPlacement, review.Reason);
        Assert.Equal(Placement("first"), review.ActivePlacement);
        Assert.Equal(Placement("second"), review.Placement);
        var resolved = Resolved(plan, Inputs).Tree;
        Assert.Contains(Id("first"), resolved.ActiveOrder);
        Assert.DoesNotContain(Id("second"), resolved.ActiveOrder);
        Assert.Equal(Id("demo-one"), resolved.Links[new(Placement("first"), "demo")]);
        Assert.Equal(Id("demo-two"), resolved.Links[new(Placement("second"), "demo")]);
        Assert.Equal("highlights", plan.Tree.Nodes[Assert.Single(plan.Tree.Unplaced)].LabelKey);
    }

    [Fact]
    public void PreservesNestedBindingsScopeAndThemeUntilTheOwnerChoosesTheSuggestedTheme()
    {
        var destination = new ThemeKey("demo-destination", 1);
        var suggested = new ThemeKey("demo-suggested", 1);
        var current = Tree(("role", Record("employment-record", Employment, "role", "bullet")),
            ("bullet", Record("achievement-record", Achievement, "bullet", "wording")),
            ("wording", Node("text") with { Fields = ImmutableDictionary<string, FieldKey>.Empty.Add("text", new("text")) }),
            ("scope", Node("theme-provider", "project") with { Scope = new(suggested) }),
            ("project", Record("project-record", Project, "project") with
            {
                Overrides = Tokens((StyleToken.HeadingColor, new StyleColor("#125034")))
            })).Change("body", _ => Node("stack", "role", "scope")) with
        { Theme = destination };
        var inputs = Inputs with
        {
            Themes = Inputs.Themes.Add(destination, new(null, Tokens((StyleToken.Accent, new StyleColor("#16305B")))))
                .Add(suggested, new(null, Tokens((StyleToken.Accent, new StyleColor("#552516")))))
        };
        var recipe = Preset("sequential-columns") with { SuggestedTheme = suggested };
        var plan = Applied(recipe, current, inputs);
        Assert.Equal(destination, plan.Tree.Theme);
        Assert.Equal(new FieldKey("text"), plan.Tree.Nodes[Id("wording")].Fields["text"]);
        Assert.Equal(Id("wording"), Assert.Single(plan.Tree.Nodes[Id("bullet")].Children).Node);
        Assert.Equal(current.Nodes[Id("scope")].Scope, plan.Tree.Nodes[Id("scope")].Scope);
        Assert.Equal(Id("project"), Assert.Single(plan.Tree.Nodes[Id("scope")].Children).Node);
        var resolved = Resolved(plan, inputs);
        Assert.Equal(new StyleColor("#125034"), resolved.Styles[Id("project")].Tokens[StyleToken.HeadingColor].Value);
        Assert.Equal(suggested, TemplateCompiler.Compile(recipe, current, inputs, useSuggestedTheme: true).Plan?.Tree.Theme);
        Assert.Equal("THEME_UNAVAILABLE", TemplateCompiler.Compile(recipe, current, Inputs).Issue?.Code);
    }

    [Fact]
    public void RejectsUnavailableAndInvalidRecipeDependenciesEvenWithNoMatchingSelection()
    {
        var current = Tree();
        var section = new TemplateSection(RecordKind.Project, new("project-record", 8));
        var recipe = new TemplateRecipe(TemplateLayout.SingleColumn, [new([section])]);
        Assert.Equal("TEMPLATE_COMPONENT", TemplateCompiler.Compile(recipe, current, Inputs).Issue?.Code);
        Assert.Equal("TEMPLATE_LAYOUT", TemplateCompiler.Compile(recipe with { Regions = default }, current, Inputs).Issue?.Code);
        var unsupported = section with { Component = new("project-record", 1), Variant = "arbitrary" };
        Assert.Equal("UNSUPPORTED_VARIANT", TemplateCompiler.Compile(recipe with { Regions = [new([unsupported])] }, current, Inputs).Issue?.Code);
        Assert.Equal("INVALID_TOKEN", TemplateCompiler.Compile(recipe with
        {
            Regions = [new([]) { Overrides = Tokens((StyleToken.Paper, new StylePaper(PaperSize.Letter))) }]
        }, current, Inputs).Issue?.Code);
    }

    [Fact]
    public void ExportsOnlyReusableDependenciesAndDropsOriginalText()
    {
        var theme = new ThemeKey("approved-theme", 1);
        var font = new FontFaceKey("approved-font", 1);
        var original = new DraftItemId(Draft, "owner-original-wording");
        var tree = Tree(("original", Record("text", original, "original-wording") with
        {
            Fields = ImmutableDictionary<string, FieldKey>.Empty.Add("text", new("text"))
        })) with
        { Theme = theme };
        var inputs = Inputs with
        {
            Items = Inputs.Items.Add(original, Selection(null, "text")),
            Themes = Inputs.Themes.Add(theme, new(null, Tokens((StyleToken.BodyFont, new StyleFont(font))))),
            Fonts = [font]
        };
        Assert.Equal("TEMPLATE_DEPENDENCY", TemplateExporter.Export(tree, inputs, new()).Issue?.Code);
        Assert.Equal("TEMPLATE_DEPENDENCY", TemplateExporter.Export(tree, inputs, new() { Themes = [theme] }).Issue?.Code);
        var portable = Assert.IsType<TemplateRecipe>(
            TemplateExporter.Export(tree, inputs, new() { Themes = [theme], Fonts = [font] }).Recipe);
        Assert.Empty(Assert.Single(portable.Regions).Sections);
        Assert.DoesNotContain("original-wording", JsonSerializer.Serialize(portable), StringComparison.Ordinal);
        var plan = Applied(portable, tree, inputs);
        Assert.Equal(original, Assert.Single(plan.Review).Item);
        Assert.Contains(Id("original"), plan.Tree.Unplaced);
    }

    [Fact]
    public void KeepsExistingWordingForReviewWhenCustomRecipeIsNarrower()
    {
        var key = new ComponentKey("approved-project", 2);
        var definition = Assert.IsType<CustomComponentDefinition>(CustomComponentDefinition.Read("""
            {"schemaVersion":1,"name":"Approved Project","recordKind":"project","blocks":[
                {"id":"text","version":1,"slots":{"text":{"field":"overview"}}}]}
            """));
        var current = Tree(("project", Record("project-record", Project, "project")));
        var inputs = Inputs with { CustomComponents = Inputs.CustomComponents.Add(key, definition) };
        var section = new TemplateSection(RecordKind.Project, key);
        var recipe = new TemplateRecipe(TemplateLayout.SingleColumn, [new([section])]);
        var needsReview = Applied(recipe, current, inputs);
        var issue = Assert.Single(needsReview.Review);
        Assert.Equal(TemplateReviewReason.IncompatibleComponent, issue.Reason);
        Assert.Equal(Id("project"), Assert.Single(needsReview.Tree.Unplaced));
        Assert.Equal(current.Nodes[Id("project")].Component, needsReview.Tree.Nodes[Id("project")].Component);

        var compatible = inputs with { Items = inputs.Items.SetItem(Project, Selection(RecordKind.Project, "overview")) };
        var plan = Applied(recipe, current, compatible);
        Assert.Empty(plan.Review);
        Assert.Equal(key, plan.Tree.Nodes[Id("project")].Component);
        Assert.Equal("TEMPLATE_DEPENDENCY", TemplateExporter.Export(plan.Tree, compatible, new()).Issue?.Code);
        var exported = TemplateExporter.Export(plan.Tree, compatible, new() { Components = [key] });
        Assert.Equal(key, Assert.Single(Assert.Single(Assert.IsType<TemplateRecipe>(exported.Recipe).Regions).Sections).Component);
    }

    [Fact]
    public void ManualDraftKeepsAnEditableSidebarBeforeAnyItemsAreAssigned()
    {
        var manual = new DraftItemId(Draft, "text");
        var tree = Tree(("text", Record("text", manual, "manual") with
        {
            Fields = ImmutableDictionary<string, FieldKey>.Empty.Add("text", new("text"))
        }));
        var inputs = Inputs with { Items = Inputs.Items.Add(manual, Selection(null, "text")) };
        var plan = Applied(Preset("sidebar"), tree, inputs);
        var resolved = Resolved(plan, inputs).Tree;
        var active = resolved.ActiveOrder.Select(id => resolved.Nodes[id]).ToArray();
        Assert.Empty(Assert.Single(active, node => node.Component.Id == "sidebar").Children);
        Assert.Equal(Id("text"), Assert.Single(Assert.Single(active, node => node.Component.Id == "column").Children).Node);
        Assert.Empty(plan.Tree.Unplaced);
    }

    [Fact]
    public void CollapsedSidebarKeepsMainStylesOutOfTheIdentityAndExportsTheRemainingLayout()
    {
        var current = Tree(("intro", Record("about-record", About, "intro")),
            ("project", Record("project-record", Project, "project")));
        var original = Assert.IsType<TemplatePresets.Preset>(TemplatePresets.Find("sidebar", 1)).Recipe;
        var main = original.Regions[0] with
        {
            Overrides = Tokens((StyleToken.Accent, new StyleColor("#223344")))
        };
        var recipe = original with { Regions = original.Regions.SetItem(0, main) };
        var plan = Applied(recipe, current, Inputs);
        var resolved = Resolved(plan, Inputs);
        Assert.Equal(new StyleColor("#244A82"), resolved.Styles[Id("intro")].Tokens[StyleToken.Accent].Value);
        Assert.Equal(new StyleColor("#223344"), resolved.Styles[Id("project")].Tokens[StyleToken.Accent].Value);
        var portable = Assert.IsType<TemplateRecipe>(TemplateExporter.Export(plan.Tree, Inputs, new()).Recipe);
        Assert.Equal(TemplateLayout.SingleColumn, portable.Layout);
        Assert.Equal(new StyleColor("#223344"), Assert.Single(portable.Regions).Overrides[StyleToken.Accent]);
    }

    [Fact]
    public void RecoversTheSameSummaryPlacementWhenTheOwnerRestoresTheSlot()
    {
        var current = Tree(("intro", Record("about-record", About, "intro", "summary")),
            ("summary", Record("summary-block", About, "summary"))).Change("body", _ => Node("stack", "intro"));
        var withoutSummary = Applied(Preset("single-column") with { Summary = false }, current, Inputs);
        Assert.Equal(Placement("summary"), Assert.Single(withoutSummary.Review).Placement);
        Assert.Equal(Id("summary"), Assert.Single(withoutSummary.Tree.Unplaced));
        var restored = Applied(Preset("single-column"), withoutSummary.Tree, Inputs);
        Assert.Empty(restored.Review);
        Assert.Equal(Id("summary"), Assert.Single(restored.Tree.Nodes[Id("intro")].Children).Node);
        Assert.Equal(Placement("summary"), restored.Tree.Nodes[Id("summary")].Placement);
    }

    private static TemplatePlan Applied(TemplateRecipe recipe, DesignTree tree, DesignInputs inputs)
    {
        var result = TemplateCompiler.Compile(recipe, tree, inputs);
        Assert.Null(result.Issue);
        return Assert.IsType<TemplatePlan>(result.Plan);
    }

    private static ResolvedDesign Resolved(TemplatePlan plan, DesignInputs inputs) =>
        Assert.IsType<ResolvedDesign>(DesignResolver.Resolve(plan.Tree, inputs).Design);

    private static (DesignTree Tree, DraftItemId Project, DraftItemId Degree, LinkSlotId Demo, DesignInputs Inputs) Student()
    {
        var student = new DraftId("student-owner", "student");
        var identity = new DraftItemId(student, "student-identity");
        var degree = new DraftItemId(student, "student-degree");
        var project = new DraftItemId(student, "student-project");
        NodeId NodeId(string key) => new(student, key);
        PlacementId Place(string key) => new(student, key);
        DesignNode NodeFor(string component, params string[] children) => new(new ComponentKey(component, 1))
        {
            Children = [.. children.Select(key => new DesignEdge(NodeId(key)))]
        };

        var tree = new DesignTree(student, NodeId("doc"), new Dictionary<NodeId, DesignNode>
        {
            [NodeId("doc")] = NodeFor("document", "page"),
            [NodeId("page")] = NodeFor("page-layout", "body"),
            [NodeId("body")] = NodeFor("stack", "about", "degree", "project"),
            [NodeId("about")] = NodeFor("about-record", "summary") with { Item = identity, Placement = Place("about") },
            [NodeId("summary")] = NodeFor("summary-block") with { Item = identity, Placement = Place("summary") },
            [NodeId("degree")] = NodeFor("education-record") with { Item = degree, Placement = Place("degree") },
            [NodeId("project")] = NodeFor("project-record", "demo") with { Item = project, Placement = Place("project") },
            [NodeId("demo")] = NodeFor("link") with { LinkKey = "student-demo" }
        }.ToImmutableDictionary());
        var inputs = new DesignInputs
        {
            Items = ImmutableDictionary<DraftItemId, DesignSelection>.Empty
                .Add(identity, Selection(RecordKind.About, "summary"))
                .Add(degree, Selection(RecordKind.Education, "credential"))
                .Add(project, Selection(RecordKind.Project, "name", "overview") with { Links = ["student-demo"] })
        };
        return (tree, project, degree, new LinkSlotId(Place("project"), "student-demo"), inputs);
    }
}
