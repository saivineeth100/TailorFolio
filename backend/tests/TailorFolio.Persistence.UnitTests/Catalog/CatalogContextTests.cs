using Microsoft.EntityFrameworkCore;
using TailorFolio.Domain.Catalog;
using TailorFolio.Persistence.Catalog;

namespace TailorFolio.Persistence.UnitTests.Catalog;

public sealed class CatalogContextTests
{
    [Fact]
    public void MapsCompositeIdentityWithoutAccountTables()
    {
        using var database = new CatalogContext(new DbContextOptionsBuilder<CatalogContext>().UseNpgsql().Options);
        var entity = Assert.Single(database.Model.GetEntityTypes());
        Assert.Equal(typeof(ComponentKey), entity.ClrType);
        Assert.Equal(["Id", "Version"], entity.FindPrimaryKey()!.Properties.Select(p => p.Name));
    }
}
