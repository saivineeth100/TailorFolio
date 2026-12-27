using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using TailorFolio.Domain.Profiles;

namespace TailorFolio.Domain.Catalog;

public static class RecordComponents
{
    public sealed record Variant(string Id, string Label)
    {
        public BlockPresentation? Presentation { get; init; }
        public BlockPresentation? HeadingPresentation { get; init; }
        public decimal GapScale { get; init; } = 1;
    }

    public sealed record Definition(string Id, int Version, RecordKind Kind, string Name, string Section)
    {
        public string? TitleField { get; init; }
        public bool RequiresTitle { get; init; }
        public bool RequiresDetails { get; init; }
        public bool Inline { get; init; }
        public int? TitleLevel { get; init; }
        public decimal TitleScale { get; init; } = 1;
        public BlockPresentation? Presentation { get; init; }
        public BlockPresentation? TitlePresentation { get; init; }
        public BlockPresentation? HeaderPresentation { get; init; }
        public BlockPresentation? HeadingPresentation { get; init; }
        public BlockPresentation? DetailPresentation { get; init; }
        public ImmutableArray<string> SectionAliases { get; init; } = [];
        public ImmutableArray<string> HeadingFields { get; init; } = [];
        public ImmutableArray<string> DetailFields { get; init; } = [];
        public ImmutableArray<string> SeparateFields { get; init; } = [];
        public ImmutableArray<Variant> Variants { get; init; } = [];
    }

    private sealed record Seed(ImmutableArray<string> CustomVariants, Definition[] Records);

    private static readonly Seed Catalog = Load();
    private static readonly FrozenDictionary<ComponentKey, Definition> Registrations = Catalog.Records
        .ToFrozenDictionary(value => new ComponentKey(value.Id, value.Version));
    private static readonly FrozenDictionary<string, string> Sections = Registrations.Values
        .Where(value => value.Version == 1)
        .SelectMany(value => value.SectionAliases.Append(value.Kind.ToString().ToLowerInvariant())
            .Select(key => KeyValuePair.Create(key, value.Section)))
        .ToFrozenDictionary();

    public static IReadOnlyCollection<ComponentKey> Keys => Registrations.Keys;

    public static Definition? Find(ComponentKey key) => Registrations.GetValueOrDefault(key);

    public static RecordKind? FindKind(ComponentKey key) => Find(key)?.Kind;

    public static bool AllowsVariant(ComponentKey key, string variant) =>
        Find(key) is { } definition
            ? definition.Variants.Any(choice => choice.Id == variant)
            : Catalog.CustomVariants.Contains(variant);

    public static string? SectionLabel(string key) => Sections.GetValueOrDefault(key);

    private static Seed Load()
    {
        using var seed = typeof(RecordComponents).Assembly.GetManifestResourceStream("record-components.json")
            ?? throw new InvalidOperationException("Missing record component seed.");
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        var catalog = JsonSerializer.Deserialize<Seed>(seed, options)
            ?? throw new InvalidOperationException("Invalid record component seed.");
        if (catalog.CustomVariants.IsDefault || catalog.Records is not { Length: > 0 } ||
            catalog.Records.Any(definition =>
            !Enum.IsDefined(definition.Kind) || string.IsNullOrWhiteSpace(definition.Section) || string.IsNullOrWhiteSpace(definition.Name) ||
            definition.TitleScale <= 0 || definition.Variants.IsDefaultOrEmpty ||
            definition.Variants.Any(choice => string.IsNullOrWhiteSpace(choice.Id) ||
                string.IsNullOrWhiteSpace(choice.Label) || choice.GapScale <= 0) ||
            definition.Variants.DistinctBy(choice => choice.Id).Count() != definition.Variants.Length))
            throw new InvalidOperationException("Invalid record component definition.");
        return catalog;
    }
}
