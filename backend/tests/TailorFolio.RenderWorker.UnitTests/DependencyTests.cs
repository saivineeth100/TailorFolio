namespace TailorFolio.RenderWorker.UnitTests;

public sealed class DependencyTests
{
    [Fact]
    public void RenderWorkerIsIsolatedFromStorageAndUnrelatedHosts()
    {
        var libraries = RuntimeDependencies.Read();
        Assert.Contains("TailorFolio.RenderWorker", libraries);
        Assert.Contains("TailorFolio.Contracts", libraries);
        Assert.DoesNotContain("TailorFolio.Application", libraries);
        Assert.DoesNotContain("TailorFolio.Persistence", libraries);
        Assert.DoesNotContain("Npgsql", libraries);
    }
}
