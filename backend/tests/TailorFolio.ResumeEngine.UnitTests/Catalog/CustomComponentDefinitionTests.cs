using System.Text.Json;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.ResumeEngine.UnitTests.Catalog;

public sealed class CustomComponentDefinitionTests
{
    [Fact]
    public void KeepsAnOrderedProjectRecipeWithOneFieldPerSlot()
    {
        var definition = CustomComponentDefinition.Read("""
            {
              "schemaVersion": 1,
              "name": "Project highlight",
              "recordKind": "project",
              "blocks": [
                {"id":"heading","version":1,"slots":{"text":{"field":"name"}}},
                {"id":"text","version":1,"slots":{"text":{"field":"overview","editable":true}}},
                {"id":"link","version":1,"slots":{"destination":{"field":"links"},"label":{"field":"caption","editable":true}}},
                {"id":"spacer","version":1,"slots":{}}
              ]
            }
            """);
        Assert.NotNull(definition);
        Assert.Equal("Project highlight", definition.Name);
        Assert.Equal(RecordKind.Project, definition.RecordKind);
        Assert.Equal(["heading", "text", "link", "spacer"], definition.Blocks.Select(block => block.Key.Id));
        Assert.Equal(new ComponentKey("text", 1), definition.Blocks[1].Key);
        Assert.Equal(new ComponentSlotBinding(new FieldKey("overview"), true), definition.Blocks[1].Slots["text"]);
        Assert.False(definition.Blocks[2].Slots["destination"].Editable);
        Assert.Empty(definition.Blocks[3].Slots);
    }

    [Theory]
    [InlineData("employment", """{"id":"date-range","version":1,"slots":{"start":{"field":"start"},"end":{"field":"end"}}}""")]
    [InlineData("employment", """{"id":"bullet-list","version":1,"slots":{"items":{"field":"responsibilities"}}}""")]
    [InlineData("contact", """{"id":"contact-item","version":1,"slots":{"value":{"field":"email"}}}""")]
    public void AcceptsCompatibleTypedSlots(string recordKind, string block) =>
        Assert.NotNull(CustomComponentDefinition.Read(Recipe(block, recordKind)));

    [Theory]
    [InlineData("award", "body", false)]
    [InlineData("award", "significance", true)]
    [InlineData("publication", "citation", true)]
    [InlineData("publication", "authors", false)]
    [InlineData("publication", "publisher", false)]
    public void EnforcesWordingPolicyForAwardAndPublicationSlots(string kind, string field, bool editable)
    {
        var block = JsonSerializer.Serialize(new { id = "text", version = 1, slots = new { text = new { field, editable = true } } });
        Assert.Equal(editable, CustomComponentDefinition.Read(Recipe(block, kind)) is not null);
    }

    [Theory]
    [InlineData("""{"id":"heading","version":2,"slots":{"text":{"field":"name"}}}""")]
    [InlineData("""{"id":"custom-block","version":1,"slots":{}}""")]
    [InlineData("""{"id":"heading","version":1,"slots":{"text":{"field":"overview"}},"template":"<script/>"}""")]
    [InlineData("""{"id":"heading","version":1,"slots":{"text":{"field":"overview"}},"style":"color:red"}""")]
    [InlineData("""{"id":"heading","version":1,"slots":{"text":{"field":"name","editable":true}}}""")]
    [InlineData("""{"id":"heading","version":1,"slots":{"text":{"field":"notes"}}}""")]
    [InlineData("""{"id":"heading","version":1,"slots":{"text":{"field":"context"}}}""")]
    [InlineData("""{"id":"heading","version":1,"slots":{"text":{"field":"employer"}}}""")]
    [InlineData("""{"id":"text","version":1,"slots":{"text":{"field":["purpose","overview"]}}}""")]
    [InlineData("""{"id":"text","version":1,"slots":{"text":{"field":"purpose","field":"overview"}}}""")]
    [InlineData("""{"id":"text","version":1,"slots":{"text":null}}""")]
    [InlineData("""{"id":"text","version":1,"slots":{"extra":{"field":"name"}}}""")]
    [InlineData("""{"id":"text","version":1,"slots":{}}""")]
    [InlineData("""{"id":"link","version":1,"slots":{"destination":{"field":"overview"}}}""")]
    [InlineData("""{"id":"date-range","version":1,"slots":{"start":{"field":"name"}}}""")]
    [InlineData("""{"id":"bullet-list","version":1,"slots":{"items":{"field":"name"}}}""")]
    public void RejectsUnsupportedOrUnsafeRecipes(string block) =>
        Assert.Null(CustomComponentDefinition.Read(Recipe(block)));

    [Fact]
    public void BoundsExpansionAndRequiresAKnownSchemaAndRecordKind()
    {
        const string spacer = """{"id":"spacer","version":1,"slots":{}}""";
        Assert.NotNull(CustomComponentDefinition.Read(Recipe(string.Join(",", Enumerable.Repeat(spacer, 32)))));
        Assert.Null(CustomComponentDefinition.Read(Recipe(string.Join(",", Enumerable.Repeat(spacer, 33)))));
        Assert.Null(CustomComponentDefinition.Read(Recipe(spacer, "6")));
        Assert.Null(CustomComponentDefinition.Read(Recipe(spacer, schemaVersion: 2)));
        Assert.Null(CustomComponentDefinition.Read(null));
        Assert.Null(CustomComponentDefinition.Read(new string(' ', 32_769) + Recipe(spacer)));
    }

    private static string Recipe(string blocks, string kind = "project", int schemaVersion = 1) =>
        $$"""{"schemaVersion":{{schemaVersion}},"name":"Highlight","recordKind":"{{kind}}","blocks":[{{blocks}}]}""";
}
