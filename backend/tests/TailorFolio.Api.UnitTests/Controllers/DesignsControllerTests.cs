using TailorFolio.Api.Controllers;
using TailorFolio.Application.Catalog;
using TailorFolio.Contracts.Catalog;
using TailorFolio.Domain.Catalog;

namespace TailorFolio.Api.UnitTests.Controllers;

public sealed class DesignsControllerTests : IComponentCatalog
{
    private CancellationToken? receivedToken;

    public Task<IReadOnlyList<CatalogComponent>> ListCustomAsync(string actor, Guid? workspace, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CatalogComponent>>([]);

    public Task<IReadOnlyList<ComponentKey>> ListBuiltInsAsync(CancellationToken cancellationToken)
    {
        receivedToken = cancellationToken;
        return Task.FromResult<IReadOnlyList<ComponentKey>>([new ComponentKey("heading", 1)]);
    }

    [Fact]
    public async Task ForwardsCancellationAndReturnsVersionedResults()
    {
        var controller = new DesignsController(new ListComponents(this));
        var response = await controller.List("component", TestContext.Current.CancellationToken);
        Assert.Equal(TestContext.Current.CancellationToken, receivedToken);
        Assert.Equal(new ComponentVersion("heading", 1), Assert.Single(response.Items));
    }
}
