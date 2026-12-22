using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace TailorFolio.Persistence.Identity;

public sealed class AccountContext(DbContextOptions<AccountContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<WebSession> Sessions => Set<WebSession>();
    public DbSet<RoleChange> RoleChanges => Set<RoleChange>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Workspace>().HasOne<IdentityUser>().WithOne().HasForeignKey<Workspace>(x => x.OwnerId);
        builder.Entity<WebSession>().HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId);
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
