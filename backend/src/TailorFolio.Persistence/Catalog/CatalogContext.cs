using TailorFolio.Domain.Catalog;

namespace TailorFolio.Persistence.Catalog;

public sealed class CatalogContext(DbContextOptions<CatalogContext> options) : DbContext(options)
{
    public DbSet<ComponentKey> BuiltIns => Set<ComponentKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entry = modelBuilder.Entity<ComponentKey>();
        entry.ToTable("built_in_components");
        entry.Property(key => key.Id).HasMaxLength(100);
        entry.Property(key => key.Version);
        entry.HasKey(key => new { key.Id, key.Version });
        entry.HasData(new ComponentKey("heading", 1), new ComponentKey("text", 1),
            new ComponentKey("spacer", 1), new ComponentKey("date-range", 1),
            new ComponentKey("contact-item", 1), new ComponentKey("link", 1),
            new ComponentKey("bullet-list", 1));
        entry.HasData(RecordComponents.Keys);
    }
}
