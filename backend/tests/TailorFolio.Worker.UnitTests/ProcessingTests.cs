using TailorFolio.Application.Operations;

namespace TailorFolio.Worker.UnitTests;

public sealed class ProcessingTests
{
    private sealed class Queue : IWorkQueue
    {
        public List<string> Calls { get; } = [];

        public Task DispatchAsync(Owner owner, CancellationToken token)
        {
            Calls.Add("dispatch");
            return Task.CompletedTask;
        }

        public Task<Lease?> ClaimAsync(Owner owner, string worker, CancellationToken token)
        {
            Calls.Add("claim");
            return Task.FromResult<Lease?>(new(owner, Guid.NewGuid(), Commands.Operation, 1, worker, Guid.NewGuid(), 1));
        }

        public Task<bool> CompleteAsync(Lease lease, Guid result, CancellationToken token)
        {
            Calls.Add("complete");
            return Task.FromResult(false);
        }

        public Task FailAsync(Lease lease, CancellationToken token)
        {
            Calls.Add("fail");
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task CancellationLeavesRecoveryToLeaseExpiry()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var queue = new Queue();
        await Assert.ThrowsAsync<OperationCanceledException>(() => new Processor(queue).RunOnceAsync(
            new("owner", Guid.NewGuid(), "web"), "worker", (_, token) =>
            {
                cancellation.Cancel();
                throw new OperationCanceledException(token);
            }, cancellation.Token));
        Assert.Equal(["dispatch", "claim"], queue.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProcessorHonorsRejectedActivationAndFailedProcessing(bool failed)
    {
        var queue = new Queue();
        var processor = new Processor(queue);
        var activated = await processor.RunOnceAsync(new("owner", Guid.NewGuid(), "web"), "worker",
            (_, _) => failed ? throw new IOException() : Task.FromResult(Guid.NewGuid()), TestContext.Current.CancellationToken);
        Assert.False(activated);
        Assert.Equal(["dispatch", "claim", failed ? "fail" : "complete"], queue.Calls);
    }
}
