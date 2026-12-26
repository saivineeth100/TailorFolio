using System.Text.Json;
using System.Text.Json.Serialization;
using TailorFolio.Application.Operations;

namespace TailorFolio.Application.Catalog;

public sealed record SaveComponentVersion(Guid RequestId, int ExpectedVersion, JsonElement Definition)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Archive { get; init; }
}
public sealed record CustomComponentVersion(Guid Id, int Version, JsonElement Definition, bool Archived = false);
public sealed record CustomComponentResult(CustomComponentVersion? Saved, string? Error);

public interface ICustomComponents
{
    Task<CustomComponentVersion?> ReadAsync(Owner owner, Guid id, int version, CancellationToken token);
    Task<CustomComponentResult> SaveAsync(Owner owner, Guid id, SaveComponentVersion request, CancellationToken token);
}
