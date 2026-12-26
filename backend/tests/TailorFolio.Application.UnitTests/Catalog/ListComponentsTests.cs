using TailorFolio.Application.Catalog;
using TailorFolio.Domain.Catalog;

namespace TailorFolio.Application.UnitTests.Catalog;

public sealed class ListComponentsTests
{
    private sealed class Catalog(params ComponentKey[] entries) : IComponentCatalog
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<CatalogComponent>> ListCustomAsync(string actor, Guid? workspace, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CatalogComponent>>([]);

        public Task<IReadOnlyList<ComponentKey>> ListBuiltInsAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<ComponentKey>>(entries);
        }
    }

    [Fact]
    public async Task FiltersUnsupportedVersions()
    {
        var catalog = new Catalog(new ComponentKey("heading", 1), new ComponentKey("heading", 2));
        var keys = await new ListComponents(catalog).ExecuteAsync(TestContext.Current.CancellationToken);
        Assert.Equal(new ComponentKey("heading", 1), Assert.Single(keys));
    }

    [Fact]
    public async Task UnsupportedCatalogDoesNotSubstituteADifferentVersion()
    {
        var catalog = new Catalog(new ComponentKey("heading", 2), new ComponentKey("unknown", 1));
        var keys = await new ListComponents(catalog).ExecuteAsync(TestContext.Current.CancellationToken);
        Assert.Empty(keys);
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
