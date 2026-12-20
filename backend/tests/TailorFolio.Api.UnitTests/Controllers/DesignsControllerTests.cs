using TailorFolio.Api.Controllers;
using TailorFolio.Application.Catalog;
using TailorFolio.Contracts.Catalog;
using TailorFolio.Domain.Catalog;

namespace TailorFolio.Api.UnitTests.Controllers;

public sealed class DesignsControllerTests : IComponentCatalog
{
    public Task<IReadOnlyList<ComponentKey>> ListBuiltInsAsync(CancellationToken cancellationToken)
    {
        Assert.Equal(TestContext.Current.CancellationToken, cancellationToken);
        return Task.FromResult<IReadOnlyList<ComponentKey>>([new ComponentKey("heading", 1)]);
    }

    [Fact]
    public async Task ForwardsCancellationAndReturnsVersionedResults()
    {
        var controller = new DesignsController(new ListComponents(this));
        var response = await controller.List("component", TestContext.Current.CancellationToken);
        Assert.Equal(new ComponentVersion("heading", 1), Assert.Single(response.Items));
    }
}
