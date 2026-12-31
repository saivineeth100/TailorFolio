using TailorFolio.Application.Drafts;
using TailorFolio.Domain.Catalog;
using TailorFolio.Persistence.Designs;
using TailorFolio.Persistence.Profiles;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.Persistence.Drafts;

internal sealed record RevisionRow(Guid WorkspaceId, Guid Id, Guid DraftId, int Number, int DraftVersion,
    int DesignVersion, DateTimeOffset Created, Guid RequestId, string RequestFingerprint, string Restoration, string Bundle)
{
    // Owner metadata may change without rewriting the frozen recipient bundle.
    public string? Name { get; set; }
}

internal sealed record RevisionSourceRow(Guid WorkspaceId, Guid RevisionId, Guid Record, int SourceVersion,
    string Field, bool Recipient);

internal sealed record RevisionRestoration(int FormatVersion, Guid? Application, int? ApplicationVersion,
    DraftPreferences Preferences, DraftFieldRow[] Fields, RevisionDependencies Dependencies, PaperSize? Paper = null);

internal sealed record RevisionDependencies(ComponentKey[] Components, ThemeKey[] Themes);

internal static class RevisionRows
{
    internal static void ConfigureRevisions(this ModelBuilder model)
    {
        var revisions = model.Entity<RevisionRow>().ToTable("ResumeRevisions");
        revisions.HasKey(row => new { row.WorkspaceId, row.Id });
        revisions.HasIndex(row => new { row.WorkspaceId, row.DraftId, row.Number }).IsUnique();
        revisions.HasIndex(row => new { row.WorkspaceId, row.RequestId }).IsUnique();
        revisions.HasOne<DraftDesignRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, row.DraftId, row.DesignVersion }).OnDelete(DeleteBehavior.NoAction);
        revisions.Property(row => row.Name).HasMaxLength(IDraftRevisions.MaxNameLength);
        revisions.Property(row => row.Restoration).HasColumnType("jsonb");
        revisions.Property(row => row.Bundle).HasColumnType("jsonb");

        var sources = model.Entity<RevisionSourceRow>().ToTable("RevisionSources");
        sources.HasKey(row => new { row.WorkspaceId, row.RevisionId, row.Record, row.SourceVersion, row.Field });
        sources.HasIndex(row => new { row.WorkspaceId, row.Record, row.RevisionId });
        sources.HasOne<RevisionRow>().WithMany().HasForeignKey(row => new { row.WorkspaceId, Id = row.RevisionId });
        sources.HasOne<FieldRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, Id = row.Record, Version = row.SourceVersion, Key = row.Field })
            .OnDelete(DeleteBehavior.NoAction);

        model.Entity<DraftRow>().HasOne<RevisionRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, Id = row.StartingRevision }).OnDelete(DeleteBehavior.NoAction);
    }
}
