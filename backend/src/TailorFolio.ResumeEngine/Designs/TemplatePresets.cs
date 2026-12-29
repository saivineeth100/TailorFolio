using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TailorFolio.ResumeEngine.Designs;

/// <summary>Seeded starter layouts that pin the exact versions of their record components.</summary>
public static class TemplatePresets
{
    public sealed record Preset(string Id, int Version, string Name, TemplateRecipe Recipe);

    private static readonly ImmutableArray<Preset> Versions = Load();

    /// <summary>The gallery offers only the newest version of each starter.</summary>
    public static ImmutableArray<Preset> All { get; } =
        [.. Versions.GroupBy(preset => preset.Id).Select(group => group.MaxBy(preset => preset.Version)!)];

    /// <summary>Saved designs keep their exact starter even after the gallery changes.</summary>
    public static Preset? Find(string id, int version) =>
        Versions.FirstOrDefault(preset => preset.Id == id && preset.Version == version);

    private static ImmutableArray<Preset> Load()
    {
        using var seed = typeof(TemplatePresets).Assembly.GetManifestResourceStream("starter-layouts.json")
            ?? throw new InvalidOperationException("Missing starter layout seed.");
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        var presets = JsonSerializer.Deserialize<ImmutableArray<Preset>>(seed, options);
        if (presets.IsDefaultOrEmpty || presets.DistinctBy(preset => (preset.Id, preset.Version)).Count() != presets.Length ||
            presets.Any(preset => string.IsNullOrWhiteSpace(preset.Id) || preset.Version <= 0 ||
                string.IsNullOrWhiteSpace(preset.Name) || TemplateCompiler.Validate(preset.Recipe, new()) is not null))
            throw new InvalidOperationException("Invalid starter layout seed.");
        return presets;
    }
}
