using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using TailorFolio.Persistence.Designs;
using TailorFolio.Persistence.Distribution;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Engagement;
using TailorFolio.Persistence.Matching;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Identity;

public sealed class AccountContext(DbContextOptions<AccountContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public const string SharedEditorId = "e7c502a9-33d0-4c7d-b738-bfae18fd9981";

    [DbFunction("publish_homepage", "public")]
    internal static Guid? PublishHomepage(Guid workspace, Guid draft, Guid revision, Guid? expected) =>
        throw new NotSupportedException();

    public DbSet<WorkspaceMember> Memberships => Set<WorkspaceMember>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<WebSession> Sessions => Set<WebSession>();
    public DbSet<RoleChange> RoleChanges => Set<RoleChange>();

    public DbSet<PrintDefaults> Defaults => Set<PrintDefaults>();
    public DbSet<OperationReceipt> Receipts => Set<OperationReceipt>();
    public DbSet<AuditEvent> Audits => Set<AuditEvent>();
    public DbSet<OutboxEvent> Events => Set<OutboxEvent>();
    public DbSet<WorkItem> Work => Set<WorkItem>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.ReplaceService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator, WorkspacePolicies>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.UseOpenIddict();
        builder.ConfigureProfiles();
        builder.ConfigureDrafts();
        builder.ConfigureProposals();
        builder.ConfigureDesigns();
        builder.ConfigureRevisions();
        builder.ConfigureDistributions();
        builder.ConfigureEngagement();
        builder.ConfigureOperations();
        builder.ConfigureMatching();
        var grants = builder.Entity<ClientGrant>().ToTable("ClientGrants");
        grants.HasKey(g => new { g.WorkspaceId, g.Id });
        grants.HasOne<Workspace>().WithMany().HasForeignKey(g => g.WorkspaceId);
        grants.Property(g => g.Permissions).HasColumnType("jsonb");
        // The published login must never acquire management permissions, even through operator bootstrap.
        builder.Entity<IdentityUserRole<string>>().ToTable(table => table.HasCheckConstraint(
            "shared_editor_user_only", $"\"UserId\" <> '{SharedEditorId}' OR \"RoleId\" = 'User'"));
        builder.Entity<Workspace>().HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.OwnerId);
        builder.Entity<Workspace>().Property(w => w.Name).HasMaxLength(80);
        var members = builder.Entity<WorkspaceMember>().ToTable("WorkspaceMembers");
        members.HasKey(m => new { m.SpaceId, m.UserId });
        members.HasOne<Workspace>().WithMany().HasForeignKey(m => m.SpaceId);
        members.HasOne<IdentityUser>().WithMany().HasForeignKey(m => m.UserId);
        members.Property(m => m.Role).HasMaxLength(48);
        builder.Entity<PermissionRole>().ToTable("PermissionRoles").HasKey(r => new { r.Scope, r.Name });
        builder.Entity<PermissionRole>().Property(r => r.Name).HasMaxLength(48);
        builder.Entity<PermissionAssignment>().ToTable("PermissionAssignments").HasKey(a => new { a.Scope, a.UserId, a.Draft });
        builder.Entity<PermissionAssignment>().HasOne<IdentityUser>().WithMany().HasForeignKey(a => a.UserId);
        builder.Entity<PermissionChange>().ToTable("PermissionChanges").HasIndex(e => new { e.Scope, e.At });
        builder.Entity<WebSession>().HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId);
        RoleSeed.Configure(builder);
        DemoUserSeed.Configure(builder);
    }

    public async Task<IQueryable<string>> LockActiveAdminsAsync(DateTimeOffset now, CancellationToken token)
    {
        await this.LockMembershipAsync(token);
        return from grant in UserRoles
               join user in Users on grant.UserId equals user.Id
               where grant.RoleId == "Admin" && user.EmailConfirmed
                   && (user.LockoutEnd == null || user.LockoutEnd <= now)
               select user.Id;
    }

    public Task SetOwnerAsync(string ownerId, CancellationToken token) =>
        this.SetScopeAsync("app.owner_id", ownerId, token);
}

public sealed record Workspace(Guid Id, string OwnerId, int PolicyVersion)
{
    public string? Name { get; init; }
    public DateTimeOffset? DeletedAt { get; init; }
}
public sealed record WorkspaceMember(Guid SpaceId, string UserId, string Role);
public sealed record WebSession(Guid Id, string UserId, DateTimeOffset Expires);
public sealed record RoleChange(Guid Id, string Actor, string Target, string Role, bool Assign, bool Allowed, DateTimeOffset At);

// Empty scope denotes the site. Workspace assignments always target a specific draft.
public sealed record PermissionRole(Guid Scope, string Name, string[] Rights, Guid Version);
public sealed record PermissionAssignment(Guid Scope, string UserId, Guid Draft, string Role);
public sealed record PermissionChange(Guid Id, Guid Scope, string Actor, string Subject, string Action,
    string? Before, string? After, DateTimeOffset At);
