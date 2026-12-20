namespace TailorFolio.Contracts.Catalog;

public sealed record ComponentList(IReadOnlyList<ComponentVersion> Items);

public sealed record ComponentVersion(string Id, int Version)
{
    public string Origin => "built-in";
}
