using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Seeding;

namespace TailorFolio.Persistence.Operations;

internal enum Capability { Read, Edit, Share, Approve, Manage, Owner }

internal static class WorkspaceAccess
{
    internal static string[]? BuiltIn(string? role) => role switch
    {
        "Admin" => ["Edit", "Share", "Approve", "Manage"],
        "Editor" => ["Edit", "Share"],
        "Reviewer" => ["Approve"],
        "Viewer" => [],
        _ => null
    };

    internal static async Task<string[]?> RightsAsync(AccountContext db, Guid scope, string? role, CancellationToken token)
    {
        if (role == null) return null;
        return BuiltIn(role) ?? await db.Set<PermissionRole>().Where(r => r.Scope == scope && r.Name == role)
            .Select(r => r.Rights).SingleOrDefaultAsync(token);
    }

    internal static async Task<AccessMap> MapAsync(AccountContext db, Owner owner, CancellationToken token)
    {
        // Only called after ResolveAsync verified ownership or membership under the owner lock.
        var role = await MembershipAsync(db, owner, token) ?? "Admin";
        var rights = await RightsAsync(db, owner.Workspace, role, token) ?? [];
        if (role == "Admin") return new(rights, []);
        var overrides = await db.Set<PermissionAssignment>().Where(a => a.Scope == owner.Workspace && a.UserId == owner.Actor)
            .ToArrayAsync(token);
        var custom = overrides.Any(a => BuiltIn(a.Role) == null)
            ? await db.Set<PermissionRole>().Where(r => r.Scope == owner.Workspace).ToDictionaryAsync(r => r.Name, r => r.Rights, token)
            : [];
        return new(rights, overrides.ToDictionary(a => a.Draft, a => BuiltIn(a.Role) ?? custom.GetValueOrDefault(a.Role) ?? []));
    }

    internal static Task<bool> SiteAdminAsync(AccountContext db, string actor, CancellationToken token) =>
        db.UserRoles.AnyAsync(r => r.UserId == actor && r.RoleId == "Admin", token);

    internal static async Task<string?> MembershipAsync(AccountContext db, Owner owner, CancellationToken token)
    {
        if (owner.Workspace == DemoUserSeed.Team && await SiteAdminAsync(db, owner.Actor, token)) return "Admin";
        return await db.Memberships.AsNoTracking().Where(m => m.SpaceId == owner.Workspace && m.UserId == owner.Actor)
            .Select(m => m.Role).SingleOrDefaultAsync(token);
    }

    internal static async Task<Workspace?> ResolveAsync(AccountContext db, Owner owner, TimeProvider clock,
        Capability capability, CancellationToken token, Guid? draft = null)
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
        if (role == null) return null;
        if (draft.HasValue && role != "Admin")
            role = await db.Set<PermissionAssignment>().Where(a => a.Scope == owner.Workspace &&
                a.UserId == owner.Actor && a.Draft == draft).Select(a => a.Role).SingleOrDefaultAsync(token) ?? role;
        var rights = await RightsAsync(db, owner.Workspace, role, token);
        if (rights == null || capability != Capability.Read && !rights.Contains(capability.ToString())) return null;
        if (capability != Capability.Read)
            await db.SetScopeAsync("app.member_write", owner.Workspace.ToString(), token);
        return workspace;
    }
}

public sealed record AccessMap(string[] Rights, Dictionary<Guid, string[]> Overrides)
{
    internal bool Allows(Capability capability, Guid? draft = null) =>
        (draft is Guid id && Overrides.TryGetValue(id, out var rights) ? rights : Rights).Contains(capability.ToString());
}
