namespace TailorFolio.Infrastructure.UnitTests;

public sealed class DependencyTests
{
    [Fact]
    public void InfrastructureIsIsolatedFromStorageAndUnrelatedHosts()
    {
        var libraries = RuntimeDependencies.Read("TailorFolio.Infrastructure");
        Assert.Contains("TailorFolio.Application", libraries);
        Assert.DoesNotContain("TailorFolio.Mcp", libraries);
        Assert.DoesNotContain("TailorFolio.Persistence", libraries);
        Assert.DoesNotContain("Npgsql", libraries);
    }
}
