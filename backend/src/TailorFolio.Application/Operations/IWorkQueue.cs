namespace TailorFolio.Application.Operations;

public sealed record Lease(Owner Owner, Guid Id, string Kind, long Version, string Worker, Guid Token, int Attempt);

/// <summary>Each call owns a short transaction. Do expensive work outside the lease claim.</summary>
public interface IWorkQueue
{
    Task DispatchAsync(Owner owner, CancellationToken token);
    Task<Lease?> ClaimAsync(Owner owner, string worker, CancellationToken token);
    Task<bool> CompleteAsync(Lease lease, Guid result, CancellationToken token);
    Task FailAsync(Lease lease, CancellationToken token);
}
