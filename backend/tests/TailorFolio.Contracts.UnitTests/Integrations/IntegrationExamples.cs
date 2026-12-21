using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;

namespace TailorFolio.Contracts.UnitTests.Integrations;

internal static class IntegrationExamples
{
    private static readonly string Guide = Read("04-INTEGRATIONS.md").ReplaceLineEndings("\n");

    public static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

    public static JsonObject Fixture() => Parse(Read("integration-v1.json"));

    public static JsonObject Parse(string json) =>
        JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })
            ?.AsObject() ?? throw new InvalidDataException("Missing fixture object.");

    // Exercise the published examples themselves. A missing example must not fall through to a later section.
    public static string Block(string section, int index = 0, string language = "json")
    {
        var sections = Guide.Split($"\n### {section} ", StringSplitOptions.None);
        if (sections.Length != 2)
            throw new InvalidDataException($"Expected one integrations section {section}.");

        var body = sections[1].Split("\n##")[0];
        var blocks = body.Split($"\n```{language}\n", StringSplitOptions.None);
        if (blocks.Length <= index + 1)
            throw new InvalidDataException($"Missing {language} example {index + 1} in section {section}.");
        return blocks[index + 1].Split("\n```")[0];
    }

    public static JsonObject Example(string section, int index = 0) => Parse(Block(section, index));

    public static bool Accepts(this JsonSchema schema, JsonNode? node) =>
        node is not null && schema.Evaluate(JsonSerializer.SerializeToElement(node)).IsValid;

    public static string[] Handles(this JsonNode? list) =>
        list?.AsArray().Select(value => value?.GetValue<string>() ?? throw new InvalidDataException()).ToArray()
        ?? throw new InvalidDataException("Missing handles.");

    // Reuse Q01's markers, including the other owner's selected text. Never echo a failed payload.
    private static readonly string[] Forbidden = Parse(Read("evidence-v1.json"))["workspaces"]!.AsArray()
        .SelectMany(space => space!["markers"]!.AsObject()
            .Where(marker => space["id"]!.GetValue<string>() != "workspace-a" || marker.Key != "selected")
            .Select(marker => marker.Value!.GetValue<string>())).ToArray();

    public static bool ContainsRestrictedText(JsonNode node)
    {
        var json = node.ToJsonString();
        return Forbidden.Any(marker => json.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }
}
