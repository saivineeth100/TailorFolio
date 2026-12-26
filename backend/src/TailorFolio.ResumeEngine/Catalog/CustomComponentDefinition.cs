using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.ResumeEngine.Catalog;

public sealed record ComponentSlotBinding(FieldKey Field, bool Editable);
public sealed record ComponentBlock(ComponentKey Key, IReadOnlyDictionary<string, ComponentSlotBinding> Slots);

public sealed class CustomComponentDefinition
{
    private const int SchemaVersion = 1;
    private const int MaxBlocks = 32;
    private const int MaxNameLength = 120;
    private const int MaxJsonLength = 32_768;
    private static readonly JsonSerializerOptions Schema = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        MaxDepth = 8
    };

    private CustomComponentDefinition(string name, RecordKind recordKind, IReadOnlyList<ComponentBlock> blocks)
    {
        Name = name;
        RecordKind = recordKind;
        Blocks = blocks;
    }

    public string Name { get; }
    public RecordKind RecordKind { get; }
    public IReadOnlyList<ComponentBlock> Blocks { get; }

    /// <summary>
    /// Validates a portable recipe. Bindings describe fields on one record kind.
    /// The caller must resolve each binding using the selected record's current field policy before rendering.
    /// </summary>
    public static CustomComponentDefinition? Read(string? json)
    {
        if (json is null || json.Length > MaxJsonLength) return null;
        try
        {
            return Validate(JsonSerializer.Deserialize<Recipe>(json, Schema));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static CustomComponentDefinition? Validate(Recipe? recipe)
    {
        if (recipe is not { SchemaVersion: SchemaVersion, Blocks.Length: > 0 and <= MaxBlocks } ||
            string.IsNullOrWhiteSpace(recipe.Name) || recipe.Name.Length > MaxNameLength ||
            recipe.Name.Any(char.IsControl) ||
            !Enum.TryParse<RecordKind>(recipe.RecordKind, ignoreCase: true, out var kind) ||
            !string.Equals(Enum.GetName(kind), recipe.RecordKind, StringComparison.OrdinalIgnoreCase))
            return null;

        var blocks = new List<ComponentBlock>(recipe.Blocks.Length);
        foreach (var candidate in recipe.Blocks)
        {
            var block = ValidateBlock(candidate, kind);
            if (block is null) return null;
            blocks.Add(block);
        }
        return new CustomComponentDefinition(recipe.Name, kind, blocks.AsReadOnly());
    }

    private static ComponentBlock? ValidateBlock(Block? block, RecordKind kind)
    {
        if (block is not { Id: { } id, Version: > 0, Slots: { } mappings } || string.IsNullOrWhiteSpace(id))
            return null;
        var key = new ComponentKey(id, block.Version);
        var slots = BuiltIns.FindSlots(key);
        if (slots is null || mappings.Count > slots.Count || (mappings.Count == 0 && slots.Count > 0))
            return null;

        var validated = new Dictionary<string, ComponentSlotBinding>(StringComparer.Ordinal);
        foreach (var slot in slots)
        {
            if (!mappings.TryGetValue(slot.Name, out var binding))
            {
                if (slot.Required) return null;
                continue;
            }
            if (binding?.Field is not { } field || field == "context" ||
                !ProfileRules.IsStandardField(kind, field) || !MatchesSlot(slot.Kind, field) ||
                (binding.Editable && (slot.Kind == ComponentSlotKind.Link || !ProfileRules.AllowsDraftWording(kind, field, false))))
                return null;

            validated.Add(slot.Name, new ComponentSlotBinding(new FieldKey(field), binding.Editable));
        }
        // Unknown slots must be rejected even if all required slots were valid.
        return validated.Count == mappings.Count ? new ComponentBlock(key, validated.ToFrozenDictionary()) : null;
    }

    private static bool MatchesSlot(ComponentSlotKind slot, string field) => slot switch
    {
        ComponentSlotKind.Text => field is not ("ongoing" or "nonExpiring" or "links"),
        ComponentSlotKind.StartDate => field is "start" or "issued",
        ComponentSlotKind.EndDate => field is "end" or "expiry",
        ComponentSlotKind.Link => field is "website" or "social" or "verificationUrl" or "links",
        ComponentSlotKind.Lines => field is "responsibilities" or "duties" or "modules" or "topics" or "coursework",
        _ => false
    };

    private sealed record Recipe(int SchemaVersion, string? Name, string? RecordKind, Block?[]? Blocks);
    private sealed record Block(string? Id, int Version, Dictionary<string, Binding?>? Slots);
    private sealed record Binding(string? Field, bool Editable);
}
