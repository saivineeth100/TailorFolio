namespace TailorFolio.Worker.UnitTests;

public sealed class DependencyTests
{
    [Fact]
    public void WorkerIsIsolatedFromStorageAndUnrelatedHosts()
    {
        var libraries = RuntimeDependencies.Read();
        Assert.Contains("TailorFolio.Worker", libraries);
        Assert.Contains("TailorFolio.Application", libraries);
        Assert.DoesNotContain("TailorFolio.Api", libraries);
        Assert.DoesNotContain("TailorFolio.Persistence", libraries);
        Assert.DoesNotContain("Npgsql", libraries);
    }
}
