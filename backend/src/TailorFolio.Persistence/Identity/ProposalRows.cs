using TailorFolio.Application.Proposals;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Identity;

internal sealed record ProposalRow(Guid WorkspaceId, Guid Id, Guid DraftId, Guid Item, string Key, Guid SourceRecord,
    int SourceVersion, int DraftVersion, Guid Application, int JobVersion, int DesignVersion, int PolicyVersion,
    string Actor, string Client, Guid? GrantId, int? GrantVersion, Guid RequestId, string Fingerprint, string Text, string Reason)
{
    public ProposalState State { get; init; }
    public int? AppliedVersion { get; init; }
    public string? PreviousReplacement { get; init; }

    public override string ToString() => nameof(ProposalRow);
}

internal static class ProposalRows
{
    internal static void ConfigureProposals(this ModelBuilder model)
    {
        var proposals = model.Entity<ProposalRow>().ToTable("DraftProposals", table =>
        {
            table.HasCheckConstraint("proposal_grant_pair", """("GrantId" IS NULL) = ("GrantVersion" IS NULL)""");
            table.HasCheckConstraint("proposal_state", """
                ("State" = 'Accepted') = ("AppliedVersion" IS NOT NULL)
                AND ("AppliedVersion" IS NOT NULL OR "PreviousReplacement" IS NULL)
                AND "State" IN ('Pending', 'Accepted', 'Rejected', 'Undone')
                """);
        });
        proposals.HasKey(p => new { p.WorkspaceId, p.Id });
        proposals.HasIndex(p => new { p.WorkspaceId, p.Actor, p.Client, p.RequestId }).IsUnique();
        proposals.Property(p => p.Fingerprint).HasMaxLength(64);
        proposals.Property(p => p.Text).HasMaxLength(5000);
        proposals.Property(p => p.Reason).HasMaxLength(500);
        proposals.Property(p => p.State).HasConversion<string>().HasMaxLength(16);
        proposals.HasOne<DraftFieldRow>().WithMany()
            .HasForeignKey(p => new { p.WorkspaceId, p.DraftId, p.Item, p.Key }).OnDelete(DeleteBehavior.NoAction);
        proposals.HasOne<FieldRow>().WithMany()
            .HasForeignKey(p => new { p.WorkspaceId, Id = p.SourceRecord, Version = p.SourceVersion, p.Key })
            .OnDelete(DeleteBehavior.NoAction);
        proposals.HasOne<ClientGrant>().WithMany()
            .HasForeignKey(p => new { p.WorkspaceId, Id = p.GrantId }).OnDelete(DeleteBehavior.NoAction);
    }
}
