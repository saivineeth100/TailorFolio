using System.Text.Json;
using TailorFolio.Application.Operations;

namespace TailorFolio.Application.Catalog;

public sealed record SaveComponentVersion(Guid RequestId, int ExpectedVersion, JsonElement Definition);
public sealed record CustomComponentVersion(Guid Id, int Version, JsonElement Definition);
public sealed record CustomComponentResult(CustomComponentVersion? Saved, string? Error);

public interface ICustomComponents
{
    Task<CustomComponentVersion?> ReadAsync(Owner owner, Guid id, int version, CancellationToken token);
    Task<CustomComponentResult> SaveAsync(Owner owner, Guid id, SaveComponentVersion request, CancellationToken token);
}
