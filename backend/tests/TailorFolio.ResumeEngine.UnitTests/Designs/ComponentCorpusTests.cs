using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Catalog;
using TailorFolio.ResumeEngine.Designs;
using static TailorFolio.ResumeEngine.UnitTests.Designs.DesignFixture;

namespace TailorFolio.ResumeEngine.UnitTests.Designs;

public sealed class ComponentCorpusTests
{
    private static readonly ComponentKey Highlight = new("q05-highlight", 1);
    private static readonly FieldKey Overview = new("overview");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResolvesCorpusWithExactVersionsAndChecksRestrictedAndCyclicDependencies(bool custom)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "components-v1.json")));
        var fixture = file.RootElement;
        Assert.Equal("components-v1", fixture.GetProperty("revision").GetString());
        var properties = fixture.GetProperty("project").EnumerateObject().ToArray();
        var fields = properties.Select(field => new ProfileField(field.Name, field.Value.GetString()!, Visibility.Eligible)).ToArray();
        Assert.True(ProfileRules.Valid(RecordKind.Project, fields));
        var longFields = fields.Select(field => field.Key == Overview.Value
            ? field with { Value = new string('x', 300) } : field).ToArray();
        Assert.True(ProfileRules.Valid(RecordKind.Project, longFields));

        var recipe = Assert.IsType<CustomComponentDefinition>(
            CustomComponentDefinition.Read(fixture.GetProperty("recipe").GetRawText()));
        var selected = Selection(RecordKind.Project, properties.Select(field => field.Name).ToArray());
        var colors = fixture.GetProperty("colors");
        var saved = new StyleColor(colors.GetProperty("saved").GetString()!);
        var accent = new StyleColor(colors.GetProperty("accent").GetString()!);
        var local = new StyleColor(colors.GetProperty("local").GetString()!);
        var preset = new ThemeKey("component-corpus", 1);
        var inputs = Inputs with
        {
            Items = Inputs.Items.SetItem(Project, selected),
            CustomComponents = Inputs.CustomComponents.Add(Highlight, recipe),
            Themes = Inputs.Themes.Add(preset, new(null, Tokens((StyleToken.Accent, saved))))
        };
        var source = Record("project-record", Project, "main", "description");
        var description = Node("text") with { Fields = ImmutableDictionary<string, FieldKey>.Empty.Add("text", Overview) };
        var tree = custom
            ? Tree(("project", source with { Component = Highlight, Children = [] }), ("sibling", Node("stack")))
            : Tree(("project", source), ("description", description), ("sibling", Node("stack")))
                .Change("body", _ => Node("stack", "project", "sibling"));
        tree = tree.Change("project", node => node with { Overrides = Tokens((StyleToken.HeadingColor, local)) })
            with
        { Theme = preset, Overrides = Tokens((StyleToken.Accent, accent)) };

        var resolution = Assert.IsType<ResolvedDesign>(DesignResolver.Resolve(tree, inputs).Design);
        Assert.Equal(Id("project"), resolution.Tree.Placements[Placement("main")]);
        Assert.Equal(local, resolution.Styles[Id("project")].Tokens[StyleToken.HeadingColor].Value);
        Assert.Equal(accent, resolution.Styles[Id("sibling")].Tokens[StyleToken.HeadingColor].Value);
        Assert.Equal(accent, resolution.Styles[Id("project")].Reset[StyleToken.HeadingColor].Inherited?.Value);
        var fromPreset = Assert.IsType<ResolvedDesign>(DesignResolver.Resolve(tree with { Overrides = Tokens() }, inputs).Design);
        Assert.Equal(saved, fromPreset.Styles[Id("sibling")].Tokens[StyleToken.HeadingColor].Value);

        var hidden = inputs with { Items = inputs.Items.SetItem(Project, selected with { Fields = selected.Fields.Remove(Overview) }) };
        AssertRejected(tree, hidden, custom ? "SOURCE_UNAVAILABLE" : "SOURCE_KEY_MISMATCH");
        var empty = inputs with { Items = inputs.Items.SetItem(Project, Selection(RecordKind.Project)) };
        AssertRejected(tree, empty, custom ? "SOURCE_UNAVAILABLE" : "SOURCE_KEY_MISMATCH");
        if (!custom)
        {
            var emptyRecord = Tree(("project", source with { Children = [] }));
            Assert.NotNull(DesignResolver.Resolve(emptyRecord, empty).Design);
        }

        var cycle = tree.Change("project", node => node with { Children = [.. node.Children, new(Id("body"))] });
        AssertRejected(cycle, inputs, "TEMPLATE_CYCLE");
        const int unsupportedVersion = 99;
        var future = tree.Change("project", node => node with { Component = new(node.Component.Id, unsupportedVersion) });
        AssertRejected(future, inputs, "COMPONENT_UNAVAILABLE");
    }

    [Fact]
    public void RejectsRecursiveCustomRecipesAndPrivateSourceBindings()
    {
        var fixture = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "components-v1.json")))!;
        var recursive = fixture["recipe"]!.DeepClone();
        recursive["blocks"]![0]!["id"] = Highlight.Id;
        Assert.Null(CustomComponentDefinition.Read(recursive.ToJsonString()));

        foreach (var restricted in fixture["restricted"]!.AsObject())
        {
            var invalid = fixture["recipe"]!.DeepClone();
            invalid["blocks"]![0]!["slots"]!["text"]!["field"] = restricted.Key;
            Assert.Null(CustomComponentDefinition.Read(invalid.ToJsonString()));
        }
    }

    private static void AssertRejected(DesignTree tree, DesignInputs inputs, string code)
    {
        var result = DesignResolver.Resolve(tree, inputs);
        Assert.Null(result.Design);
        Assert.Equal(code, result.Issue?.Code);
    }
}
