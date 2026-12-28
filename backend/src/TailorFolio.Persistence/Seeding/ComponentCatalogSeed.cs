using TailorFolio.Domain.Catalog;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.Persistence.Seeding;

internal static class ComponentCatalogSeed
{
    internal static ComponentKey[] Keys() => BuiltIns.PrimitiveKeys.Concat(RecordComponents.Keys)
        .OrderBy(key => key.Id, StringComparer.Ordinal).ThenBy(key => key.Version).ToArray();
}
