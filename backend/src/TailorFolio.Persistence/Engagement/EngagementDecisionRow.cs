using TailorFolio.Application.Engagement;
using TailorFolio.Persistence.Distribution;

namespace TailorFolio.Persistence.Engagement;

internal sealed record EngagementDecisionRow(Guid WorkspaceId, Guid Id, Guid Distribution, Guid? Navigation, Guid? Occurrence,
    Guid? Intent, string RuleVersion, EngagementClass Classification, ClassificationReason Reason, DateTimeOffset DecidedAt,
    AutomationKind? Automation);

internal static class EngagementDecisionRows
{
    internal static void ConfigureEngagement(this ModelBuilder builder)
    {
        var decisions = builder.Entity<EngagementDecisionRow>().ToTable("EngagementDecisions", table =>
        {
            table.HasCheckConstraint("engagement_decision_source", """
                ("Navigation" IS NOT NULL AND "Occurrence" IS NULL AND "Intent" IS NULL)
                OR ("Navigation" IS NULL AND "Occurrence" IS NOT NULL AND "Intent" IS NOT NULL)
                """);
            table.HasCheckConstraint("engagement_decision_automation",
                """ ("Classification" = 'SuspectedAutomation') = ("Automation" IS NOT NULL) """);
        });
        decisions.HasKey(row => new { row.WorkspaceId, row.Id });
        decisions.HasIndex(row => new { row.WorkspaceId, row.Distribution, row.Navigation, row.RuleVersion })
            .IsUnique().HasFilter(""" "Navigation" IS NOT NULL """).HasDatabaseName("engagement_navigation_version");
        decisions.HasIndex(row => new { row.WorkspaceId, row.Distribution, row.Occurrence, row.Intent, row.RuleVersion })
            .IsUnique().HasFilter(""" "Occurrence" IS NOT NULL """).HasDatabaseName("engagement_link_version");
        decisions.HasOne<WebPageRequest>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, row.Distribution, row.Navigation }).OnDelete(DeleteBehavior.Cascade);
        decisions.HasOne<WebLinkRequest>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, row.Distribution, row.Occurrence, row.Intent }).OnDelete(DeleteBehavior.Cascade);
        decisions.Property(row => row.RuleVersion).HasMaxLength(32);
        decisions.Property(row => row.Classification).HasConversion<string>().HasMaxLength(24);
        decisions.Property(row => row.Reason).HasConversion<string>().HasMaxLength(32);
        decisions.Property(row => row.Automation).HasConversion<string>().HasMaxLength(24);
    }
}
