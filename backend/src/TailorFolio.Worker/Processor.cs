using TailorFolio.Application.Operations;

namespace TailorFolio.Worker;

/// <summary>Run one scoped dispatch and claim. Only a committed activation counts as success.</summary>
public sealed class Processor(IWorkQueue queue)
{
    public async Task<bool> RunOnceAsync(Owner owner, string worker,
        Func<Lease, CancellationToken, Task<Guid>> process, CancellationToken token)
    {
        await queue.DispatchAsync(owner, token);
        var lease = await queue.ClaimAsync(owner, worker, token);
        if (lease is null) return false;
        Guid result;
        try
        {
            result = await process(lease, token);
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            // A cancelled worker leaves recovery to lease expiry. Never log processor inputs.
            await queue.FailAsync(lease, token);
            return false;
        }
        return await queue.CompleteAsync(lease, result, token);
    }
}
