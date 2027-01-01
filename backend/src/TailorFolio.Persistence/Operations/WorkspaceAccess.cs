using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Seeding;

namespace TailorFolio.Persistence.Operations;

internal enum Capability { Read, Edit, Approve, Manage, Owner }

internal static class WorkspaceAccess
{
    internal static bool Allows(string? role, Capability capability) => role switch
    {
        "Admin" => capability != Capability.Owner,
        "Editor" => capability is Capability.Read or Capability.Edit,
        "Reviewer" => capability is Capability.Read or Capability.Approve,
        "Viewer" => capability == Capability.Read,
        _ => false
    };

    internal static Task<bool> SiteAdminAsync(AccountContext db, string actor, CancellationToken token) =>
        db.UserRoles.AnyAsync(r => r.UserId == actor && r.RoleId == "Admin", token);

    internal static async Task<string?> MembershipAsync(AccountContext db, Owner owner, CancellationToken token)
    {
        if (owner.Workspace == DemoUserSeed.Team && await SiteAdminAsync(db, owner.Actor, token)) return "Admin";
        return await db.Memberships.AsNoTracking().Where(m => m.SpaceId == owner.Workspace && m.UserId == owner.Actor)
            .Select(m => m.Role).SingleOrDefaultAsync(token);
    }

    internal static async Task<Workspace?> ResolveAsync(AccountContext db, Owner owner, TimeProvider clock,
        Capability capability, CancellationToken token)
    {
        var role = capability == Capability.Owner ? null : await MembershipAsync(db, owner, token);
        if (role != null)
            await db.SetScopeAsync("app.member_space", owner.Workspace.ToString(), token);
        var workspace = await db.Workspaces.AsNoTracking().SingleOrDefaultAsync(w => w.Id == owner.Workspace, token);
        if (workspace is null) return null;

        // All members serialize against the same owner lock. Acquire both in stable order
        // for users who belong to each other's spaces. Recheck membership after waiting.
        foreach (var id in new[] { owner.Actor, workspace.OwnerId }.Distinct().Order(StringComparer.Ordinal))
            await db.LockOwnerAsync(id, token);
        // A concurrent rename or deletion may have committed while the lock was pending.
        workspace = await db.Workspaces.AsNoTracking().SingleOrDefaultAsync(
            w => w.Id == owner.Workspace && w.DeletedAt == null, token);
        if (workspace is null) return null;
        var now = clock.GetUtcNow();
        if (!await db.Users.AnyAsync(u => u.Id == owner.Actor && u.EmailConfirmed &&
            (u.LockoutEnd == null || u.LockoutEnd <= now) &&
            db.UserRoles.Any(r => r.UserId == u.Id && r.RoleId == "User"), token)) return null;
        if (workspace.OwnerId == owner.Actor) return workspace;
        if (capability == Capability.Owner) return null;
        role = await MembershipAsync(db, owner, token);
        if (!Allows(role, capability)) return null;
        if (capability != Capability.Read)
            await db.SetScopeAsync("app.member_write", owner.Workspace.ToString(), token);
        return workspace;
    }
}
