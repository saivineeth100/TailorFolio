using TailorFolio.Application.Operations;

namespace TailorFolio.Application.Distribution;

public sealed record CreateDistribution(Guid RequestId, Guid Revision, DateTimeOffset ExpiresAt);

public sealed record DistributionReference(Guid Id, Guid Revision, string SharePath, DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt);

public sealed record DistributionResult(DistributionReference? Saved, string? Error);

public interface IDistributions
{
    Task<DistributionResult> CreateAsync(Owner owner, CreateDistribution request, CancellationToken token);
    Task<DistributionReference?> RevokeAsync(Owner owner, Guid id, CancellationToken token);
}

public interface IRecipientDistributions
{
    Task<string?> ReadAsync(string reference, CancellationToken token);
}
