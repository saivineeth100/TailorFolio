using System.Text.Json;
using TailorFolio.Application.Catalog;
using TailorFolio.Domain.Catalog;
using TailorFolio.Persistence.Designs;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.Persistence.Catalog;

internal sealed class ComponentCatalog(CatalogContext database, AccountContext accounts, TimeProvider clock) : IComponentCatalog
{
    public async Task<IReadOnlyList<ComponentKey>> ListBuiltInsAsync(CancellationToken cancellationToken) =>
        await database.BuiltIns.AsNoTracking()
            .OrderBy(key => key.Id).ThenBy(key => key.Version)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CatalogComponent>> ListCustomAsync(string actor, Guid? workspace, CancellationToken token)
    {
        await using var tx = await accounts.Database.BeginTransactionAsync(token);
        await accounts.SetOwnerAsync(actor, token);
        var id = workspace ?? await accounts.Workspaces.AsNoTracking().Where(row => row.OwnerId == actor && row.DeletedAt == null)
            .OrderBy(row => row.Name != null).ThenBy(row => row.Id).Select(row => (Guid?)row.Id).FirstOrDefaultAsync(token);
        if (id is not { } owned || await OperationsStore.AuthorizeAsync(accounts, new(actor, owned, "catalog"), clock, token) is null)
            return [];

        var versions = accounts.Set<CustomComponentRow>().AsNoTracking().Where(row => row.WorkspaceId == owned);
        var latest = await versions.Where(row => !versions.Any(next => next.Id == row.Id && next.Version > row.Version))
            .OrderBy(row => row.Id).ToArrayAsync(token);
        return latest.Where(row => !row.Archived && CustomComponentDefinition.Read(row.Definition) is not null)
            .Select(row => new CatalogComponent(new(row.Id.ToString(), row.Version),
                JsonSerializer.Deserialize<JsonElement>(row.Definition))).ToArray();
    }
}
