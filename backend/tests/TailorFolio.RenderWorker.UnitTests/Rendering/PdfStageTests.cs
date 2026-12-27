using TailorFolio.RenderWorker.Rendering;

namespace TailorFolio.RenderWorker.UnitTests.Rendering;

public sealed class PdfStageTests : IDisposable
{
    private static readonly byte[] Package = """{"formatVersion":1,"document":{}}"""u8.ToArray();
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("tailorfolio-pdf-test-");

    [Fact]
    public async Task ReplaysTheOriginalBytesAndRejectsDifferentInputForTheSameJob()
    {
        var job = Guid.NewGuid();
        var stage = new PdfStage(directory.FullName);
        var expected = "%PDF-first"u8.ToArray();
        var first = await stage.SaveAsync(job, Package, (_, _) => Task.FromResult(expected), TestContext.Current.CancellationToken);
        var second = await stage.SaveAsync(job, Package, UnexpectedRender, TestContext.Current.CancellationToken);

        Assert.Equal(first, second);
        Assert.Equal(expected, await File.ReadAllBytesAsync(Path.Combine(directory.FullName, job.ToString("N"), "resume.pdf"),
            TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => stage.SaveAsync(job, Package.Concat(new byte[] { (byte)' ' }).ToArray(), UnexpectedRender,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InterruptedOrInvalidAttemptsLeaveNoStagedOutput()
    {
        var job = Guid.NewGuid();
        var stage = new PdfStage(directory.FullName);
        await Assert.ThrowsAsync<InvalidDataException>(() => stage.SaveAsync(job,
            """{"formatVersion":1,"document":{},"restoration":{}}"""u8.ToArray(), UnexpectedRender, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => stage.SaveAsync(job, Package,
            (_, _) => Task.FromResult(new byte[] { 1, 2, 3 }), TestContext.Current.CancellationToken));

        using var cancelled = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stage.SaveAsync(job, Package, (_, _) =>
        {
            cancelled.Cancel();
            return Task.FromResult("%PDF-cancelled"u8.ToArray());
        }, cancelled.Token));
        Assert.Empty(directory.GetFileSystemInfos());
    }

    [Fact]
    public async Task CompetingRendersReturnOneCompleteStage()
    {
        var job = Guid.NewGuid();
        var stage = new PdfStage(directory.FullName);
        var attempts = 0;
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<byte[]> Render(ReadOnlyMemory<byte> _, CancellationToken token)
        {
            var attempt = Interlocked.Increment(ref attempts);
            if (attempt == 2) ready.SetResult();
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            return "%PDF-"u8.ToArray().Concat([(byte)attempt]).ToArray();
        }

        var token = TestContext.Current.CancellationToken;
        var results = await Task.WhenAll(stage.SaveAsync(job, Package, Render, token),
            stage.SaveAsync(job, Package, Render, token));
        Assert.Equal(results[0], results[1]);
        Assert.Single(directory.GetDirectories());
    }

    private static Task<byte[]> UnexpectedRender(ReadOnlyMemory<byte> _, CancellationToken __) =>
        throw new InvalidOperationException("Replay or invalid input must not start a renderer.");

    public void Dispose() => directory.Delete(recursive: true);
}
