using TailorFolio.Application.Matching;
using TailorFolio.Domain.Matching;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Matching;

internal sealed record JobVersion(Guid WorkspaceId, Guid Id, int Version, Guid RequestId, DateTimeOffset At,
    string Label, string Role, DateOnly Date, string? Company, string? Description, Guid[] ExcludedRecords);
internal sealed record EvidenceVersion(Guid WorkspaceId, Guid Record, int Version, Guid RequestId, DateTimeOffset At,
    EvidenceSetting Setting, Guid[] Roles, Guid[] Projects, bool Excluded);
internal sealed record VocabularyVersion(Guid WorkspaceId, int Version, Guid RequestId, DateTimeOffset At, bool Undo);
internal sealed record TagTerm(Guid WorkspaceId, int Version, Guid Id, string Name, string[] Aliases);
internal sealed record TagLink(Guid WorkspaceId, int Version, Guid Term, Guid Record, Approval Approval);

internal static class MatchingRows
{
    internal static void ConfigureMatching(this ModelBuilder model)
    {
        var jobs = model.Entity<JobVersion>().ToTable("JobVersions");
        jobs.HasKey(x => new { x.WorkspaceId, x.Id, x.Version });
        jobs.HasIndex(x => new { x.WorkspaceId, x.RequestId }).IsUnique();
        jobs.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId);

        var evidence = model.Entity<EvidenceVersion>().ToTable("EvidenceVersions");
        evidence.HasKey(x => new { x.WorkspaceId, x.Record, x.Version });
        evidence.HasIndex(x => new { x.WorkspaceId, x.RequestId }).IsUnique();
        evidence.HasOne<ProfileRecord>().WithMany().HasForeignKey(x => new { x.WorkspaceId, x.Record });
        evidence.Property(x => x.Setting).HasConversion<string>();

        var versions = model.Entity<VocabularyVersion>().ToTable("VocabularyVersions");
        versions.HasKey(x => new { x.WorkspaceId, x.Version });
        versions.HasIndex(x => new { x.WorkspaceId, x.RequestId }).IsUnique();
        versions.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId);

        var terms = model.Entity<TagTerm>().ToTable("TagTerms");
        terms.HasKey(x => new { x.WorkspaceId, x.Version, x.Id });
        terms.HasOne<VocabularyVersion>().WithMany().HasForeignKey(x => new { x.WorkspaceId, x.Version });
        var links = model.Entity<TagLink>().ToTable("TagLinks");
        links.HasKey(x => new { x.WorkspaceId, x.Version, x.Term, x.Record });
        links.HasOne<TagTerm>().WithMany().HasForeignKey(x => new { x.WorkspaceId, x.Version, x.Term });
        links.HasOne<ProfileRecord>().WithMany().HasForeignKey(x => new { x.WorkspaceId, x.Record });
        links.Property(x => x.Approval).HasConversion<string>();
    }
}
