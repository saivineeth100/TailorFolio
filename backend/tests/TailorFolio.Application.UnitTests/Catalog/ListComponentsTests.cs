using TailorFolio.Application.Catalog;
using TailorFolio.Domain.Catalog;

namespace TailorFolio.Application.UnitTests.Catalog;

public sealed class ListComponentsTests
{
    private sealed class Catalog : IComponentCatalog
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<ComponentKey>> ListBuiltInsAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<ComponentKey>>(
                [new ComponentKey("heading", 1), new ComponentKey("heading", 2)]);
        }
    }

    [Fact]
    public async Task FiltersUnsupportedVersions()
    {
        var keys = await new ListComponents(new Catalog()).ExecuteAsync(TestContext.Current.CancellationToken);
        Assert.Equal(new ComponentKey("heading", 1), Assert.Single(keys));
    }

    [Fact]
    public async Task CancelledQueryDoesNotReadStorage()
    {
        var catalog = new Catalog();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new ListComponents(catalog).ExecuteAsync(new CancellationToken(canceled: true)));
        Assert.Equal(0, catalog.Calls);
    }
}
