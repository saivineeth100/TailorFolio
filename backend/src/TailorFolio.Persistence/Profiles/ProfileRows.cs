using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Profiles;

internal sealed record ProfileRecord(Guid WorkspaceId, Guid Id, RecordKind Kind, Guid? ParentId);
internal sealed record ProfileVersion(Guid WorkspaceId, Guid Id, int Version, Guid RequestId,
    string Actor, string Client, DateTimeOffset At, int SchemaVersion, bool ManualOnly);
internal sealed record FieldRow(Guid WorkspaceId, Guid Id, int Version, string Key, string Value,
    Visibility Visibility, bool ManualOnly, string? Label, bool Descriptive);

internal static class ProfileRows
{
    internal static void ConfigureProfiles(this ModelBuilder model)
    {
        var records = model.Entity<ProfileRecord>().ToTable("ProfileRecords");
        records.HasKey(r => new { r.WorkspaceId, r.Id });
        records.Property(r => r.Kind).HasConversion<string>();
        records.HasOne<Workspace>().WithMany().HasForeignKey(r => r.WorkspaceId);
        records.HasOne<ProfileRecord>().WithMany().HasForeignKey(r => new { r.WorkspaceId, r.ParentId })
            .OnDelete(DeleteBehavior.Restrict);

        var versions = model.Entity<ProfileVersion>().ToTable("ProfileVersions");
        versions.HasKey(v => new { v.WorkspaceId, v.Id, v.Version });
        versions.HasOne<ProfileRecord>().WithMany().HasForeignKey(v => new { v.WorkspaceId, v.Id });
        versions.HasIndex(v => new { v.WorkspaceId, v.Client, v.RequestId }).IsUnique();

        var fields = model.Entity<FieldRow>().ToTable("ProfileFields");
        fields.HasKey(f => new { f.WorkspaceId, f.Id, f.Version, f.Key });
        fields.Property(f => f.Visibility).HasConversion<string>();
        fields.HasOne<ProfileVersion>().WithMany().HasForeignKey(f => new { f.WorkspaceId, f.Id, f.Version });
    }
}
