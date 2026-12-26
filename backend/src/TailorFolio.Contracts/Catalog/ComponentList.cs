using System.Text.Json;
using System.Text.Json.Serialization;

namespace TailorFolio.Contracts.Catalog;

public sealed record ComponentList(IReadOnlyList<ComponentVersion> Items);

public sealed record ComponentVersion(string Id, int Version)
{
    public string Origin => Definition.HasValue ? "custom" : "built-in";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Definition { get; init; }
}
