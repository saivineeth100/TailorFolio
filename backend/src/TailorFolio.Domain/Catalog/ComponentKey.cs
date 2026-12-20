namespace TailorFolio.Domain.Catalog;

public sealed record ComponentKey
{
    public string Id { get; }
    public int Version { get; }

    public ComponentKey(string id, int version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        Id = id;
        Version = version;
    }
}
