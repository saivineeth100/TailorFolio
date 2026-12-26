using TailorFolio.Domain.Catalog;

namespace TailorFolio.Application.Catalog;

public interface IComponentCatalog
{
    Task<IReadOnlyList<ComponentKey>> ListBuiltInsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CatalogComponent>> ListCustomAsync(string actor, Guid? workspace, CancellationToken cancellationToken);
}
