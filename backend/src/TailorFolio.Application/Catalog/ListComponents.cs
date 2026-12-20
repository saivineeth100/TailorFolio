using TailorFolio.Domain.Catalog;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.Application.Catalog;

public sealed class ListComponents(IComponentCatalog catalog)
{
    public const string ReadScope = "catalog.read";

    public async Task<IReadOnlyList<ComponentKey>> ExecuteAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var keys = await catalog.ListBuiltInsAsync(cancellationToken);
        // A newer database may contain versions this renderer cannot safely display.
        return keys.Where(BuiltIns.CanRender).ToArray();
    }
}
