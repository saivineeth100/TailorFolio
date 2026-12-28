using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Matching;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Drafts;

internal sealed record DraftRow(Guid WorkspaceId, Guid Id, int Version, string Title, Guid? Application,
    int? ApplicationVersion, Guid? Parent, int? ParentVersion, DateTimeOffset Created, string RequestFingerprint)
{
    public int? DesignVersion { get; init; }
    public Guid? StartingRevision { get; init; }
    public Guid[] Pinned { get; init; } = [];
    public Guid[] Preferred { get; init; } = [];
    public Guid[] Excluded { get; init; } = [];
}
internal sealed record DraftFieldRow(Guid WorkspaceId, Guid DraftId, Guid Item, string Key, int Position,
    Guid Origin, Guid? SourceRecord, int? SourceVersion, string? OriginalText)
{
    public string? Replacement { get; init; }
    public bool Hidden { get; init; }
    public bool Locked { get; init; }
}

internal sealed record WordingOptionRow(Guid WorkspaceId, Guid Id, Guid Record, int SourceVersion,
    string Key, string Name, string Text);

internal static class DraftRows
{
    internal static void ConfigureDrafts(this ModelBuilder model)
    {
        var drafts = model.Entity<DraftRow>().ToTable("Drafts", table =>
        {
            table.HasCheckConstraint("draft_application_pair", """("Application" IS NULL) = ("ApplicationVersion" IS NULL)""");
            table.HasCheckConstraint("draft_parent_pair", """("Parent" IS NULL) = ("ParentVersion" IS NULL)""");
        });
        drafts.PrimitiveCollection(d => d.Pinned).HasDefaultValue(Array.Empty<Guid>());
        drafts.PrimitiveCollection(d => d.Preferred).HasDefaultValue(Array.Empty<Guid>());
        drafts.PrimitiveCollection(d => d.Excluded).HasDefaultValue(Array.Empty<Guid>());
        drafts.HasKey(d => new { d.WorkspaceId, d.Id });
        drafts.HasOne<Workspace>().WithMany().HasForeignKey(d => d.WorkspaceId);
        drafts.HasOne<DraftRow>().WithMany().HasForeignKey(d => new { d.WorkspaceId, d.Parent })
            .OnDelete(DeleteBehavior.NoAction);
        drafts.HasOne<JobVersion>().WithMany().HasForeignKey(d => new { d.WorkspaceId, d.Application, d.ApplicationVersion })
            .OnDelete(DeleteBehavior.NoAction);

        // The target key is also the master key, so a binding cannot point at a different field.
        var fields = model.Entity<DraftFieldRow>().ToTable("DraftFields", table =>
            table.HasCheckConstraint("draft_field_content", """
                ("SourceRecord" IS NOT NULL AND "SourceVersion" IS NOT NULL AND "OriginalText" IS NULL)
                OR ("SourceRecord" IS NULL AND "SourceVersion" IS NULL AND "OriginalText" IS NOT NULL)
                """));
        fields.Property(f => f.Hidden).HasDefaultValue(false);
        fields.Property(f => f.Locked).HasDefaultValue(false);
        fields.HasKey(f => new { f.WorkspaceId, f.DraftId, f.Item, f.Key });
        fields.HasIndex(f => new { f.WorkspaceId, f.DraftId, f.Position }).IsUnique();
        fields.HasOne<DraftRow>().WithMany().HasForeignKey(f => new { f.WorkspaceId, f.DraftId });
        fields.HasOne<FieldRow>().WithMany().HasForeignKey(f => new { f.WorkspaceId, f.SourceRecord, f.SourceVersion, f.Key })
            .OnDelete(DeleteBehavior.NoAction);

        var options = model.Entity<WordingOptionRow>().ToTable("WordingOptions");
        options.HasKey(o => new { o.WorkspaceId, o.Id });
        options.HasIndex(o => new { o.WorkspaceId, o.Record, o.Key, o.Id });
        options.HasOne<FieldRow>().WithMany().HasForeignKey(o => new { o.WorkspaceId, o.Record, o.SourceVersion, o.Key });
    }
}
