using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Designs;

internal sealed record CustomComponentRow(Guid WorkspaceId, Guid Id, int Version, string Definition);
internal sealed record DraftDesignRow(Guid WorkspaceId, Guid DraftId, int Version, int SavedDraftVersion, string Document);
internal sealed record DraftPlacementRow(Guid WorkspaceId, Guid DraftId, int DesignVersion, string Placement,
    string Node, Guid Item, bool Active);

internal static class DesignRows
{
    internal static void ConfigureDesigns(this ModelBuilder model)
    {
        var components = model.Entity<CustomComponentRow>().ToTable("CustomComponentVersions");
        components.HasKey(row => new { row.WorkspaceId, row.Id, row.Version });
        components.HasOne<Workspace>().WithMany().HasForeignKey(row => row.WorkspaceId);
        components.Property(row => row.Definition).HasColumnType("jsonb");

        var drafts = model.Entity<DraftDesignRow>().ToTable("DraftDesignVersions");
        drafts.HasIndex(row => new { row.WorkspaceId, row.DraftId, row.SavedDraftVersion }).IsUnique();
        drafts.HasKey(row => new { row.WorkspaceId, row.DraftId, row.Version });
        drafts.HasOne<DraftRow>().WithMany().HasForeignKey(row => new { row.WorkspaceId, row.DraftId });
        drafts.Property(row => row.Document).HasColumnType("jsonb");

        var placements = model.Entity<DraftPlacementRow>().ToTable("DraftPlacements");
        placements.HasKey(row => new { row.WorkspaceId, row.DraftId, row.DesignVersion, row.Placement });
        placements.HasIndex(row => new { row.WorkspaceId, row.DraftId, row.DesignVersion, row.Item });
        placements.HasOne<DraftDesignRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, row.DraftId, row.DesignVersion });
    }
}
