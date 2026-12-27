using System.Collections.Immutable;
using System.Text.Json;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Catalog;
using TailorFolio.ResumeEngine.Designs;
using TailorFolio.ResumeEngine.Documents;
using static TailorFolio.ResumeEngine.UnitTests.Designs.DesignFixture;

namespace TailorFolio.ResumeEngine.UnitTests.Documents;

public sealed class DocumentResolverTests
{
    [Fact]
    public void UpgradesImplicitProjectLinksWithoutChangingApprovedOutputOrDuplicatingExistingLinks()
    {
        var styled = Record("project-record", Project, "main") with
        {
            Variant = "compact",
            Overrides = Tokens((StyleToken.HeadingColor, new StyleColor("#165A54")))
        };
        var tree = Tree(("project", styled),
            ("repeat", Record("project-record", Project, "repeat", "existing")),
            ("existing", Node("link") with { LinkKey = "links" }),
            ("hidden", Record("project-record", Project, "hidden")))
            .Change("body", _ => Node("stack", "project", "repeat", "hidden"));
        var inputs = Inputs with
        {
            Items = Inputs.Items.SetItem(Project,
                Selection(RecordKind.Project, "name", "links", "overview") with { Links = ["links"] })
        };
        var snapshot = new DocumentSnapshot(tree, inputs,
            [Field(Project, "name", "Project"), Field(Project, "links", "https://example.invalid/a\nhttps://example.invalid/b"),
             Field(Project, "overview", "Description")])
        {
            Captions = [new(Placement("hidden"), new("links"), "https://example.invalid/private", true, true)]
        };
        var before = Preview(snapshot);
        var (upgraded, changes) = ProjectLinkMigration.Apply(tree, inputs);
        var after = Preview(snapshot with { Tree = upgraded });

        Assert.Equal(JsonSerializer.Serialize(before.Recipient), JsonSerializer.Serialize(after.Recipient));
        Assert.Equal(before.RecipientOrigins.Where(origin => origin.LinkSlot is not null).Select(origin => (origin.LinkSlot, origin.Source)),
            after.RecipientOrigins.Where(origin => origin.LinkSlot is not null).Select(origin => (origin.LinkSlot, origin.Source)));
        Assert.Equal(4, after.Recipient.Destinations.Length);
        Assert.DoesNotContain("private", JsonSerializer.Serialize(after.Owner), StringComparison.Ordinal);
        Assert.Equal(3, changes.Length);
        Assert.Null(Assert.Single(changes, change => change.Node == "repeat").AddedLink);
        Assert.Equal(2, changes.Count(change => change.AddedLink is not null));
        Assert.All(changes, change => Assert.Equal(1, tree.Nodes[Id(change.Node)].Component.Version));
        var replay = ProjectLinkMigration.Apply(upgraded, inputs);
        Assert.Same(upgraded, replay.Tree);
        Assert.Empty(replay.Changes);
    }

    [Fact]
    public void BuildsSeparatePreviewsInTreeOrderWithOnlyOneSourcePerFragment()
    {
        var tree = Tree(("about", Record("about-record", About, "identity", "summary")),
            ("summary", Record("summary-block", About, "summary-placement")),
            ("columns", Node("columns", "main", "aside")),
            ("main", Node("column", "work") with { ColumnWeight = 2 }),
            ("work", Node("section", "employer", "project") with { LabelKey = "experience" }),
            ("employer", Record("employment-record", Employment, "experience", "achievement")),
            ("achievement", Record("achievement-record", Achievement, "bullet")),
            ("project", Record("project-record", Project, "project-placement")),
            ("aside", Node("sidebar", "skill-section")),
            ("skill-section", Node("section", "spacer", "certificate") with { LabelKey = "credentials" }),
            ("spacer", Node("spacer")),
            ("certificate", Record("certification-record", Certificate, "certificate-placement")))
            .Change("body", _ => Node("stack", "about", "columns"));
        var inputs = Inputs with
        {
            Items = Inputs.Items
                .SetItem(About, Selection(RecordKind.About, "displayName", "summary"))
                .SetItem(Employment, Selection(RecordKind.Employment, "title", "employer"))
        };
        var source = new DocumentSnapshot(tree, inputs,
        [
            Field(Certificate, "credential", "Manual credential") with { ManualOnly = true },
            Field(Certificate, "description", "Private hidden canary") with { Hidden = true },
            Field(Project, "name", "Visible project"),
            Field(Project, "overview", "Shared wording") with { AllowsCaption = true, Locked = true, SourceChanged = true },
            Field(Project, "start", "2024"),
            Field(Achievement, "text", "One achievement"),
            Field(Employment, "title", "Engineering"),
            Field(Employment, "employer", "Example company"),
            Field(About, "displayName", "Sample applicant"),
            Field(About, "summary", "One summary")
        ])
        {
            Captions = [new(Placement("project-placement"), new("overview"), "Placement wording", false, true)]
        };

        var preview = Preview(source);
        Assert.Equal(["Sample applicant", "One summary", "Experience", "Engineering", "Example company", "One achievement",
            "Visible project", "Placement wording", "2024"], Text(preview.Recipient));
        Assert.Equal(Text(preview.Recipient).Concat(["Certifications", "Manual credential"]), Text(preview.Owner));
        var rendered = JsonSerializer.Serialize(preview.Recipient);
        Assert.DoesNotContain("Private hidden canary", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("certificate-placement", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("Shared wording", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("master-P1", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("Certifications", rendered, StringComparison.Ordinal);
        Assert.True(Assert.Single(Flatten(preview.Recipient.Root),
            item => item.Presentation == BlockPresentation.SpacedRow).KeepWithNext);
        Assert.DoesNotContain("sidebar", rendered, StringComparison.OrdinalIgnoreCase);

        var paragraph = Assert.Single(Flatten(preview.Recipient.Root), item => item.Text == "Placement wording");
        var reference = Assert.Single(preview.RecipientOrigins, item => item.Handle == paragraph.Handle);
        Assert.Equal("overview", reference.Source?.Field.Key.Value);
        Assert.Equal("master-P1", reference.Source?.Field.Record.Value);
        Assert.Equal(1, reference.Source?.Version);
        Assert.True(reference.Locked);
        Assert.Contains(preview.Diagnostics, issue => issue.Code == "SOURCE_CHANGED" && issue.Field == reference.Field);
        Assert.Contains(preview.Diagnostics, issue => issue.Code == "RECIPIENT_APPROVAL_REQUIRED");

        var approved = Assert.IsType<DocumentContent>(DocumentResolver.ResolveRecipient(source,
            [new(Certificate, new("credential"))]));
        Assert.Contains("Manual credential", Text(approved));
        Assert.DoesNotContain("Private hidden canary", Text(approved));
        var assistant = Assert.IsType<AssistantDocument>(DocumentResolver.ResolveAssistant(source,
            [new(Certificate, new("credential")), new(Project, new("name"))]));
        Assert.True(assistant.Partial);
        Assert.Equal(["Experience", "Visible project"], Text(assistant.Content));
        Assert.Equal(rendered, JsonSerializer.Serialize(Preview(source).Recipient));
    }

    [Theory]
    [InlineData("standard")]
    [InlineData("compact")]
    [InlineData("timeline")]
    public void ProjectsEmploymentPresentationWithoutChangingFactsOrExposingPrivateFields(string variant)
    {
        var tree = Tree(("role", Record("employment-record", Employment, "private-placement") with { Variant = variant }));
        var inputs = Inputs with
        {
            Items = Inputs.Items.SetItem(Employment, Selection(RecordKind.Employment, "title", "employer", "start", "overview"))
        };
        var preview = Preview(new(tree, inputs,
        [
            Field(Employment, "title", "Engineer"),
            Field(Employment, "employer", "Example company") with { Hidden = true },
            Field(Employment, "start", "2024-06"),
            Field(Employment, "overview", "Kept the service running") with { Locked = true }
        ]));
        Assert.Equal(["Engineer", "2024-06", "Kept the service running"], Text(preview.Owner));
        Assert.Equal(Text(preview.Owner), Text(preview.Recipient));
        var blocks = Flatten(preview.Recipient.Root).ToArray();
        Assert.Equal(variant, Assert.Single(blocks, item => item.Role == SemanticRole.Article).Variant);
        Assert.Equal("2024-06", Assert.Single(blocks, item => item.Presentation == BlockPresentation.DateRow).Children[0].Text);
        Assert.True(Assert.Single(preview.OwnerReferences, reference =>
            reference.Handle == Assert.Single(blocks, item => item.Text == "Kept the service running").Handle).Locked);
        Assert.DoesNotContain("private-placement", JsonSerializer.Serialize(preview.Recipient), StringComparison.Ordinal);
    }

    [Fact]
    public void InheritsTheSectionStyleAndKeepsAnIndividualOverrideAcrossLayoutChanges()
    {
        var other = new DraftItemId(Draft, "other-role");
        var additional = new DraftItemId(Draft, "new-role");
        var record = Record("employment-record", Employment, "primary");
        var tree = Tree(("experience", Node("section", "first", "second", "third") with
        {
            LabelKey = "experience",
            SectionDefault = new(record.Component, "compact")
        }), ("first", record),
            ("second", Record("employment-record", other, "secondary") with { Variant = "standard" }),
            ("third", Record("employment-record", additional, "new")))
            .Change("body", _ => Node("stack", "experience"));
        var inputs = Inputs with
        {
            Items = Inputs.Items.Add(other, Selection(RecordKind.Employment, "title"))
                .Add(additional, Selection(RecordKind.Employment, "title"))
        };
        var snapshot = new DocumentSnapshot(tree, inputs,
            [Field(Employment, "title", "First role"), Field(other, "title", "Second role"), Field(additional, "title", "New role")]);
        var before = Preview(snapshot);
        Assert.Equal(["compact", "standard", "compact"], Flatten(before.Recipient.Root)
            .Where(element => element.Role == SemanticRole.Article).Select(element => element.Variant));
        Assert.Contains(before.OwnerReferences, reference => reference.Node == Id("experience"));
        Assert.DoesNotContain(before.RecipientOrigins, reference => reference.Node == Id("experience"));

        var template = TemplatePresets.All.First();
        var next = Assert.IsType<TemplatePlan>(TemplateCompiler.Compile(template.Recipe, tree, inputs).Plan);
        var remapped = Preview(snapshot with { Tree = next.Tree });
        Assert.Equal(Text(before.Recipient), Text(remapped.Recipient));
        Assert.Equal(["compact", "standard", "compact"], Flatten(remapped.Recipient.Root)
            .Where(element => element.Role == SemanticRole.Article).Select(element => element.Variant));

        var reset = Preview(snapshot with { Tree = tree.Change("second", node => node with { Variant = null }) });
        Assert.All(Flatten(reset.Recipient.Root).Where(element => element.Role == SemanticRole.Article),
            element => Assert.Equal("compact", element.Variant));

        var unsupported = tree.Change("experience", node => node with { SectionDefault = new(record.Component, "tags") });
        Assert.Equal("UNSUPPORTED_SECTION_STYLE", DocumentResolver.Preview(snapshot with { Tree = unsupported }).Issue?.Code);
    }

    [Fact]
    public void WrapsProjectLinksInOrderWithTheInlineStyle()
    {
        var role = Record("project-record", Project, "project");
        var tree = Tree(("project", role));
        var inputs = Inputs with { Items = Inputs.Items.SetItem(Project, Selection(RecordKind.Project, "name", "links")) };
        var snapshot = new DocumentSnapshot(tree, inputs,
            [Field(Project, "name", "Project"), Field(Project, "links", "https://example.invalid/a\nhttps://example.invalid/b")]);
        var standard = Preview(snapshot).Recipient;
        var inline = Preview(snapshot with { Tree = tree.Change("project", node => node with { Variant = "inline-links" }) }).Recipient;
        Assert.Equal(Text(standard), Text(inline));
        Assert.Equal(standard.Destinations.ToArray(), inline.Destinations.ToArray());
        var links = Assert.Single(Flatten(inline.Root), node =>
            node.Presentation == BlockPresentation.WrappingRow && node.Children.All(child => child.Role == SemanticRole.Link));
        Assert.Equal(2, links.Children.Length);
    }

    [Theory]
    [InlineData("timeline")]
    [InlineData("tags")]
    public void RejectsNewVariantsOnIncompatibleRecords(string variant)
    {
        var tree = Tree(("project", Record("project-record", Project, "project") with { Variant = variant }));
        Assert.Equal("UNSUPPORTED_VARIANT", DocumentResolver.Preview(new(tree, Inputs, [])).Issue?.Code);
    }

    [Fact]
    public void OmitsUnplacedSelectionsAndKeepsRepeatedDestinationsInDistinctSlots()
    {
        var tree = Tree(("project", Record("project-record", Project, "main", "main-link")),
            ("main-link", Node("link") with { LinkKey = "links", Fields = Fields(("label", "caption")) }),
            ("repeat", Record("project-record", Project, "repeat", "repeat-link")),
            ("repeat-link", Node("link") with { LinkKey = "links", Fields = Fields(("label", "caption")) }),
            ("hidden", Record("project-record", Project, "hidden", "hidden-link")),
            ("hidden-link", Node("link") with { LinkKey = "links", Fields = Fields(("label", "caption")) }),
            ("unplaced", Record("certification-record", Certificate, "unplaced-placement")))
            .Change("body", _ => Node("stack", "project", "repeat", "hidden")) with
        { Unplaced = [Id("unplaced")] };
        var inputs = Inputs with
        {
            Items = Inputs.Items.SetItem(Project, Selection(RecordKind.Project, "name", "links", "caption") with { Links = ["links"] })
        };
        var snapshot = new DocumentSnapshot(tree, inputs,
            [Field(Project, "name", "Project"), Field(Project, "links", "https://example.invalid/demo"),
             Field(Project, "caption", "Demo") with { AllowsCaption = true }, Field(Certificate, "credential", "Needs placement")])
        {
            Captions = [new(Placement("hidden"), new("caption"), "Hidden link label", true, false)]
        };
        var preview = Preview(snapshot);
        Assert.Equal(["Project", "Demo", "Project", "Demo", "Project"], Text(preview.Recipient));
        Assert.Equal(2, preview.Recipient.Destinations.Length);
        Assert.All(preview.Recipient.Destinations, item => Assert.Equal("https://example.invalid/demo", item.Destination));
        Assert.NotEqual(preview.Recipient.Destinations[0].Handle, preview.Recipient.Destinations[1].Handle);
        Assert.Equal([new LinkSlotId(Placement("main"), "links"), new LinkSlotId(Placement("repeat"), "links")],
            preview.RecipientOrigins.Where(origin => origin.LinkSlot is not null).Select(origin => origin.LinkSlot));
        Assert.All(preview.RecipientOrigins.Where(origin => origin.LinkSlot is not null),
            origin => Assert.Equal("links", origin.Source?.Field.Key.Value));
        Assert.Contains(preview.Diagnostics, issue => issue.Code == "SLOT_UNPLACED" && issue.Node == Id("unplaced"));
        Assert.DoesNotContain("Needs placement", Text(preview.Owner));
    }

    [Theory]
    [InlineData("javascript:fixture")]
    [InlineData("data:text/plain,fixture")]
    [InlineData("//example.invalid/demo")]
    [InlineData("https://user:password@example.invalid/")]
    [InlineData("https://@example.invalid/")]
    [InlineData("https://example.invalid\\demo")]
    public void RejectsDestinationsOutsideTheWebAllowlist(string address)
    {
        var tree = Tree(("project", Record("project-record", Project, "project-placement")));
        var inputs = Inputs with { Items = Inputs.Items.SetItem(Project, Selection(RecordKind.Project, "name", "links")) };
        var preview = Preview(new(tree, inputs, [Field(Project, "name", "Project"), Field(Project, "links", address)]));
        Assert.Empty(preview.Recipient.Destinations);
        Assert.Equal(["Project"], Text(preview.Recipient));
        Assert.Contains(preview.Diagnostics, issue => issue.Code == "INVALID_DESTINATION");
    }

    [Fact]
    public void ExpandsPinnedCustomSlotsAndLeavesWithheldValuesAndMetadataOut()
    {
        var key = new ComponentKey("draft-custom", 2);
        var recipe = Assert.IsType<CustomComponentDefinition>(CustomComponentDefinition.Read("""
            {"schemaVersion":1,"name":"Private recipe name","recordKind":"project","blocks":[
                {"id":"heading","version":1,"slots":{"text":{"field":"name"}}},
                {"id":"text","version":1,"slots":{"text":{"field":"overview"}}},
                {"id":"date-range","version":1,"slots":{"start":{"field":"start"}}}]}
            """));
        var tree = Tree(("project", Record("project-record", Project, "project") with
        {
            Component = key,
            Overrides = Tokens((StyleToken.HeadingColor, new StyleColor("#165A54")))
        }));
        var preview = Preview(new(tree, Inputs with { CustomComponents = Inputs.CustomComponents.Add(key, recipe) },
            [Field(Project, "name", "Approved heading"), Field(Project, "overview", null), Field(Project, "start", "2024-02")]));
        Assert.Equal(["Approved heading", "2024-02"], Text(preview.Recipient));
        var heading = Assert.Single(Flatten(preview.Recipient.Root), element => element.Role == SemanticRole.Heading);
        Assert.Equal(new StyleColor("#165A54"), heading.Style[StyleToken.HeadingColor]);
        Assert.DoesNotContain("Private recipe name", JsonSerializer.Serialize(preview.Recipient), StringComparison.Ordinal);
        Assert.Contains(preview.Diagnostics, issue => issue.Code == "SOURCE_UNAVAILABLE" && issue.Field?.Key == new FieldKey("overview"));

        var wrong = Field(Project, "name", "Another field") with { Binding = Field(Project, "overview", null).Binding };
        var rejected = DocumentResolver.Preview(new(tree, Inputs with { CustomComponents = Inputs.CustomComponents.Add(key, recipe) }, [wrong]));
        Assert.Equal("SOURCE_KEY_MISMATCH", rejected.Issue?.Code);
        Assert.Null(rejected.Preview);

        var withVariant = tree.Change("project", node => node with { Variant = "standard" });
        var unsupported = DocumentResolver.Preview(new(withVariant,
            Inputs with { CustomComponents = Inputs.CustomComponents.Add(key, recipe) }, []));
        Assert.Equal("UNSUPPORTED_VARIANT", unsupported.Issue?.Code);
    }

    [Fact]
    public void KeepsOriginalDraftTextDistinctAndContactActionsDirect()
    {
        var original = new DraftItemId(Draft, "original");
        var tree = Tree(("about", Record("about-record", About, "about")),
            ("opening", Record("text", original, "opening") with { Fields = Fields(("text", "text")) }));
        var inputs = Inputs with
        {
            Items = Inputs.Items
                .SetItem(About, Selection(RecordKind.About, "email", "phone"))
                .Add(original, Selection(null, "text"))
        };
        var preview = Preview(new(tree, inputs, [Field(About, "email", "person@example.invalid"),
            Field(About, "phone", "+1 (555) 123-4567"), new(new(original, new("text")), "Original draft wording")]));
        Assert.Equal(["mailto:person@example.invalid", "tel:+15551234567"],
            preview.Recipient.Destinations.Select(link => link.Destination));
        var opening = Assert.Single(Flatten(preview.Recipient.Root), element => element.Text == "Original draft wording");
        Assert.Null(Assert.Single(preview.RecipientOrigins, reference => reference.Handle == opening.Handle).Source);
    }

    [Fact]
    public void KeepsPartialRecordsAndDiagnosesMissingRequiredFieldsWithoutPublishingNotes()
    {
        var tree = Tree(("project", Record("project-record", Project, "project")));
        var inputs = Inputs with { Items = Inputs.Items.SetItem(Project, Selection(RecordKind.Project, "overview", "notes")) };
        var preview = Preview(new(tree, inputs,
            [Field(Project, "overview", "The work is still visible"), Field(Project, "notes", "Restricted notes fixture")]));
        Assert.Equal(["The work is still visible"], Text(preview.Recipient));
        Assert.Equal(["The work is still visible"], Text(preview.Owner));
        Assert.Contains(preview.Diagnostics,
            issue => issue.Code == "REQUIRED_FIELD_MISSING" && issue.Field == new DraftFieldId(Project, new("name")));
    }

    private static DocumentField Field(DraftItemId item, string key, string? text)
    {
        var target = new DraftFieldId(item, new(key));
        return new(target, text) { Binding = new(target, new(Draft.Workspace, $"master-{item.Value}"), 1) };
    }

    private static DocumentPreview Preview(DocumentSnapshot snapshot)
    {
        var result = DocumentResolver.Preview(snapshot);
        Assert.Null(result.Issue);
        return Assert.IsType<DocumentPreview>(result.Preview);
    }

    private static IEnumerable<string> Text(DocumentContent content) =>
        Flatten(content.Root).Select(element => element.Text).OfType<string>();

    private static IEnumerable<SemanticElement> Flatten(SemanticElement root) =>
        new[] { root }.Concat(root.Children.SelectMany(Flatten));

    private static ImmutableDictionary<string, FieldKey> Fields(params (string Slot, string Field)[] slots) =>
        slots.ToImmutableDictionary(slot => slot.Slot, slot => new FieldKey(slot.Field));
}
