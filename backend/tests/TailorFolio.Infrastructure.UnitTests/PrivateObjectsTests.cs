using TailorFolio.Application.Operations;

namespace TailorFolio.Infrastructure.UnitTests;

public sealed class PrivateObjectsTests
{
    [Fact]
    public async Task OnlySupportedManifestsAreWrittenWithoutActorOrLeaseCredentials()
    {
        var token = TestContext.Current.CancellationToken;
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var storage = new PrivateObjects(directory.FullName);
            var lease = new Lease(new("private-owner", Guid.NewGuid(), "web"), Guid.NewGuid(),
                Commands.Operation, 1, "worker", Guid.NewGuid(), 1);
            await Assert.ThrowsAsync<InvalidOperationException>(() => storage.StageAsync(lease with { Kind = "unknown" }, token));
            Assert.Empty(directory.GetFiles());
            var id = await storage.StageAsync(lease, token);
            var content = await File.ReadAllTextAsync(Path.Combine(directory.FullName, $"{lease.Id:N}.{id:N}"), token);
            Assert.Contains(lease.Id.ToString(), content);
            Assert.DoesNotContain(lease.Owner.Actor, content);
            Assert.DoesNotContain(lease.Token.ToString(), content);
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
