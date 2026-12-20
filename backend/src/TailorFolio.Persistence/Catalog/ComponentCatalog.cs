using TailorFolio.Application.Catalog;
using TailorFolio.Domain.Catalog;

namespace TailorFolio.Persistence.Catalog;

internal sealed class ComponentCatalog(CatalogContext database) : IComponentCatalog
{
    public async Task<IReadOnlyList<ComponentKey>> ListBuiltInsAsync(CancellationToken cancellationToken) =>
        await database.BuiltIns.AsNoTracking()
            .OrderBy(key => key.Id).ThenBy(key => key.Version)
            .ToListAsync(cancellationToken);
}
