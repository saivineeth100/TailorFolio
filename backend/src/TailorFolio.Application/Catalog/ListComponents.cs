using System.Text.Json;
using TailorFolio.Domain.Catalog;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.Application.Catalog;

public sealed record CatalogComponent(ComponentKey Key, JsonElement? Definition = null);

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

    public async Task<IReadOnlyList<CatalogComponent>> ExecuteAsync(string? actor, Guid? workspace, CancellationToken cancellationToken)
    {
        var builtIns = await ExecuteAsync(cancellationToken);
        var custom = actor is null ? [] : await catalog.ListCustomAsync(actor, workspace, cancellationToken);
        return [.. builtIns.Select(key => new CatalogComponent(key)), .. custom];
    }
}
