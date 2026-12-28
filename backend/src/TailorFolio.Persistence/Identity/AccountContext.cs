using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using TailorFolio.Persistence.Designs;
using TailorFolio.Persistence.Distribution;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Matching;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Identity;

public sealed class AccountContext(DbContextOptions<AccountContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public const string SharedEditorId = "e7c502a9-33d0-4c7d-b738-bfae18fd9981";

    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<WebSession> Sessions => Set<WebSession>();
    public DbSet<RoleChange> RoleChanges => Set<RoleChange>();

    public DbSet<PrintDefaults> Defaults => Set<PrintDefaults>();
    public DbSet<OperationReceipt> Receipts => Set<OperationReceipt>();
    public DbSet<AuditEvent> Audits => Set<AuditEvent>();
    public DbSet<OutboxEvent> Events => Set<OutboxEvent>();
    public DbSet<WorkItem> Work => Set<WorkItem>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ConfigureProfiles();
        builder.ConfigureDrafts();
        builder.ConfigureProposals();
        builder.ConfigureDesigns();
        builder.ConfigureRevisions();
        var shares = builder.Entity<DistributionRow>().ToTable("ResumeDistributions", table =>
            table.HasCheckConstraint("distribution_pdf_ready_requires_job", """NOT "PdfReady" OR "PdfJob" IS NOT NULL"""));
        shares.HasKey(row => new { row.WorkspaceId, row.Id });
        shares.HasIndex(row => row.Reference).IsUnique();
        shares.HasIndex(row => row.PdfJob).IsUnique();
        shares.Property(row => row.Reference).HasMaxLength(64);
        shares.Property(row => row.Bundle).HasColumnType("jsonb");
        shares.HasOne<RevisionRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, Id = row.Revision }).OnDelete(DeleteBehavior.NoAction);
        var links = builder.Entity<DistributionLinkRow>().ToTable("DistributionLinks", table =>
            table.HasCheckConstraint("distribution_link_reference_mode", """
                ("Mode" = 'Unmeasured') = ("Reference" IS NOT NULL)
                AND "Mode" IN ('Direct', 'Unmeasured', 'Disabled')
                """));
        links.HasKey(row => new { row.WorkspaceId, row.Distribution, row.Occurrence });
        links.HasIndex(row => new { row.WorkspaceId, row.Distribution, row.Slot }).IsUnique();
        links.HasIndex(row => row.Reference).IsUnique();
        links.Property(row => row.Slot).HasMaxLength(64);
        links.Property(row => row.Reference).HasMaxLength(64);
        links.Property(row => row.Mode).HasConversion<string>().HasMaxLength(16);
        links.HasOne<DistributionRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, Id = row.Distribution }).OnDelete(DeleteBehavior.NoAction);
        var published = builder.Entity<PublishedResume>().ToTable("PublishedResume", table =>
            table.HasCheckConstraint("published_resume_site_root", $"\"Id\" = {PublishedResume.Homepage}"));
        published.Property(row => row.Id).ValueGeneratedNever();
        published.Property(row => row.Bundle).HasColumnType("jsonb");
        builder.ConfigureMatching();
        var grants = builder.Entity<ClientGrant>().ToTable("ClientGrants");
        grants.HasKey(g => new { g.WorkspaceId, g.Id });
        grants.HasOne<Workspace>().WithMany().HasForeignKey(g => g.WorkspaceId);
        grants.Property(g => g.Permissions).HasColumnType("jsonb");
        // The published login must never acquire management permissions, even through bootstrap SQL.
        builder.Entity<IdentityUserRole<string>>().ToTable(table => table.HasCheckConstraint(
            "shared_editor_user_only", $"\"UserId\" <> '{SharedEditorId}' OR \"RoleId\" = 'User'"));
        builder.Entity<Workspace>().HasOne<IdentityUser>().WithOne().HasForeignKey<Workspace>(x => x.OwnerId);
        builder.Entity<WebSession>().HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId);
        builder.Entity<PrintDefaults>().HasKey(x => x.WorkspaceId);
        builder.Entity<PrintDefaults>().HasOne<Workspace>().WithOne().HasForeignKey<PrintDefaults>(x => x.WorkspaceId);
        builder.Entity<OperationReceipt>().ToTable(table => table.HasCheckConstraint("receipt_grant_pair", """
            ("GrantId" IS NULL) = ("GrantVersion" IS NULL)
            AND ("GrantId" IS NULL OR ("GrantVersion" > 0 AND "ResultId" IS NOT NULL))
            """));
        builder.Entity<OperationReceipt>().HasKey(x => new { x.WorkspaceId, x.Id });
        builder.Entity<OperationReceipt>().HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId);
        builder.Entity<OperationReceipt>().HasIndex(x => new { x.WorkspaceId, x.Actor, x.Client, x.Operation, x.Key }).IsUnique();
        builder.Entity<AuditEvent>().HasKey(x => new { x.WorkspaceId, x.Id });
        builder.Entity<AuditEvent>().HasOne<OperationReceipt>().WithMany().HasForeignKey(x => new { x.WorkspaceId, x.Id });
        builder.Entity<OutboxEvent>().HasKey(x => new { x.WorkspaceId, x.Id, x.Kind });
        builder.Entity<OutboxEvent>().HasOne<OperationReceipt>().WithMany().HasForeignKey(x => new { x.WorkspaceId, x.Id });
        builder.Entity<WorkItem>().HasKey(x => new { x.WorkspaceId, x.Id, x.Kind });
        builder.Entity<WorkItem>().HasOne<OutboxEvent>().WithMany().HasForeignKey(x => new { x.WorkspaceId, x.Id, x.Kind });
        builder.Entity<WorkItem>().HasIndex(x => new { x.WorkspaceId, x.State, x.Available });
        foreach (var role in new[] { "User", "Admin" })
        {
            builder.Entity<IdentityRole>().HasData(new IdentityRole
            {
                Id = role,
                ConcurrencyStamp = role,
                Name = role,
                NormalizedName = role.ToUpperInvariant()
            });
        }
    }

    public async Task<IQueryable<string>> LockActiveAdminsAsync(DateTimeOffset now, CancellationToken token)
    {
        // Serialize the membership check and last-admin decision, including deployment bootstrap.
        await Database.ExecuteSqlRawAsync("LOCK TABLE \"AspNetUserRoles\" IN SHARE ROW EXCLUSIVE MODE", token);
        return from grant in UserRoles
               join user in Users on grant.UserId equals user.Id
               where grant.RoleId == "Admin" && user.EmailConfirmed
                   && (user.LockoutEnd == null || user.LockoutEnd <= now)
               select user.Id;
    }

    public async Task SetOwnerAsync(string ownerId, CancellationToken token)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Workspace access requires a transaction.");
        }
        await Database.ExecuteSqlAsync($"SELECT set_config('app.owner_id', {ownerId}, true)", token);
    }
}

public sealed record Workspace(Guid Id, string OwnerId, int PolicyVersion);
public sealed record WebSession(Guid Id, string UserId, DateTimeOffset Expires);
public sealed record RoleChange(Guid Id, string Actor, string Target, string Role, bool Assign, bool Allowed, DateTimeOffset At);
