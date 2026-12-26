using TailorFolio.Application.Catalog;
using TailorFolio.Contracts.Catalog;
using TailorFolio.Domain.Catalog;
using TailorFolio.Mcp.Tools;

namespace TailorFolio.Mcp.UnitTests.Tools;

public sealed class CatalogToolsTests : IComponentCatalog
{
    private CancellationToken? receivedToken;

    public Task<IReadOnlyList<CatalogComponent>> ListCustomAsync(string actor, Guid? workspace, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CatalogComponent>>([]);

    public Task<IReadOnlyList<ComponentKey>> ListBuiltInsAsync(CancellationToken cancellationToken)
    {
        receivedToken = cancellationToken;
        return Task.FromResult<IReadOnlyList<ComponentKey>>([new("heading", 2), new("heading", 1)]);
    }

    [Fact]
    public async Task ListsOnlyRenderableVersionsAndForwardsCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var result = await CatalogTools.ProjectAsync(new ListComponents(this), token);

        Assert.Equal(token, receivedToken);
        Assert.Equal(new ComponentVersion("heading", 1), Assert.Single(result.Items));
    }
}
