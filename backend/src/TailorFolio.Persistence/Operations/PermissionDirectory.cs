using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Seeding;

namespace TailorFolio.Persistence.Operations;

public sealed record RoleEdit(string Name, string[]? Rights, Guid? Version);
public sealed record AssignmentEdit(string Email, Guid Draft, string? Role, string? ExpectedRole);
public sealed record AssignmentView(string Email, Guid Draft, string Role);
public sealed record AccessHistory(string Actor, string Subject, string Action, string? Before, string? After, DateTimeOffset At);
public sealed record PermissionPanel(PermissionRole[] Roles, AssignmentView[] Assignments, AccessHistory[] History);

public sealed partial class WorkspaceDirectory
{
    private const int HistoryLimit = 100;
    private static readonly string[] WorkspaceRights = ["Edit", "Approve", "Share"];
    private static readonly string[] SiteRights = ["Directory", "Audit", "ManageUsers"];
    private static readonly string[] Reserved = ["Admin", "Viewer", "Editor", "Reviewer", "User", "Owner"];

    private void Record(Owner owner, string subject, string action, string? before, string? after) =>
        db.Set<PermissionChange>().Add(new(Guid.NewGuid(), owner.Workspace, owner.Actor, subject, action, before, after, clock.GetUtcNow()));

    // Site assignments supplement a live User membership. They never confer the Identity Admin role.
    public async Task<string[]> SiteRightsAsync(string actor, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        return await AssignedRightsAsync(actor, token);
    }

    public async Task ClearSiteAssignmentAsync(string actor, string target, CancellationToken token)
    {
        // Called inside the Identity membership transaction. A future regrant must start clean.
        await db.SetScopeAsync("app.manage_space", Guid.Empty.ToString(), token);
        var current = await db.Set<PermissionAssignment>().SingleOrDefaultAsync(a => a.Scope == Guid.Empty && a.UserId == target, token);
        if (current == null) return;
        db.Remove(current);
        Record(new(actor, Guid.Empty, "web"), target, "Clear site role", current.Role, null);
    }

    public async Task<string[]> AssignedRightsAsync(string actor, CancellationToken token)
    {
        if (DemoUserSeed.PublicAccount(actor)) return [];
        await db.SetOwnerAsync(actor, token);
        return await (from a in db.Set<PermissionAssignment>()
                      join r in db.Set<PermissionRole>() on new { a.Scope, Name = a.Role } equals new { r.Scope, r.Name }
                      where a.Scope == Guid.Empty && a.UserId == actor &&
                          db.UserRoles.Any(u => u.UserId == actor && u.RoleId == "User")
                      select r.Rights).SingleOrDefaultAsync(token) ?? [];
    }

    private async Task<bool> CanManageAsync(Owner owner, CancellationToken token, bool audit = false)
    {
        if (owner.Workspace != Guid.Empty) return await ManageAsync(owner, token) != null;
        var admins = await db.LockActiveAdminsAsync(clock.GetUtcNow(), token);
        if (!await admins.ContainsAsync(owner.Actor, token) &&
            !(audit && (await AssignedRightsAsync(owner.Actor, token)).Contains("Audit"))) return false;
        await db.SetScopeAsync("app.manage_space", Guid.Empty.ToString(), token);
        return true;
    }

    public async Task<PermissionPanel?> PermissionsAsync(Owner owner, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await CanManageAsync(owner, token, audit: true)) return null;
        var scope = owner.Workspace;
        var roles = await db.Set<PermissionRole>().Where(r => r.Scope == scope).OrderBy(r => r.Name).ToArrayAsync(token);
        var assignments = await (from a in db.Set<PermissionAssignment>()
                                 join u in db.Users on a.UserId equals u.Id
                                 where a.Scope == scope
                                 orderby u.Email, a.Draft
                                 select new AssignmentView(u.Email!, a.Draft, a.Role)).ToArrayAsync(token);
        var events = await db.Set<PermissionChange>().Where(c => c.Scope == scope)
            .OrderByDescending(c => c.At).ThenByDescending(c => c.Id).Take(HistoryLimit).ToListAsync(token);
        if (scope == Guid.Empty)
        {
            var site = await db.RoleChanges.OrderByDescending(c => c.At).Take(HistoryLimit).ToArrayAsync(token);
            events.AddRange(site.Select(c => new PermissionChange(c.Id, scope, c.Actor, c.Target,
                (c.Allowed ? "" : "Denied: ") + (c.Assign ? "Grant " : "Remove ") + c.Role, null, null, c.At)));
        }
        var recent = events.OrderByDescending(c => c.At).Take(HistoryLimit).ToArray();
        var ids = recent.SelectMany(c => new[] { c.Actor, c.Subject }).Distinct().ToArray();
        var names = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email, token);
        return new(roles, assignments, recent.Select(c => new AccessHistory(names.GetValueOrDefault(c.Actor) ?? c.Actor,
            names.GetValueOrDefault(c.Subject) ?? c.Subject, c.Action, c.Before, c.After, c.At)).ToArray());
    }

    public async Task<bool> EditRoleAsync(Owner owner, RoleEdit request, CancellationToken token)
    {
        var scope = owner.Workspace;
        var name = request.Name?.Trim();
        var rights = request.Rights;
        var choices = scope == Guid.Empty ? SiteRights : WorkspaceRights;
        if (string.IsNullOrEmpty(name) || name.Length > 48 || name.Any(char.IsControl) ||
            Reserved.Contains(name, StringComparer.OrdinalIgnoreCase) ||
            rights != null && (rights.Length == 0 || rights.Distinct().Count() != rights.Length ||
                rights.Any(r => !choices.Contains(r)) || rights.Contains("ManageUsers") && !rights.Contains("Directory"))) return false;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await CanManageAsync(owner, token)) return false;
        var roles = db.Set<PermissionRole>().Where(r => r.Scope == scope);
        var current = await roles.SingleOrDefaultAsync(r => r.Name == name, token);
        var previous = current == null ? null : string.Join(", ", current.Rights);
        if (current?.Version != request.Version) return false;
        if (rights == null)
        {
            if (current == null || await db.Set<PermissionAssignment>().AnyAsync(a => a.Scope == scope && a.Role == name, token) ||
                await db.Memberships.AnyAsync(m => m.SpaceId == scope && m.Role == name, token)) return false;
            db.Remove(current);
        }
        else if (current == null)
        {
            if (await roles.CountAsync(token) >= 50 ||
                await roles.AnyAsync(r => r.Name.ToUpper() == name.ToUpper(), token)) return false;
            db.Add(new PermissionRole(scope, name, rights, Guid.NewGuid()));
        }
        else db.Entry(current).CurrentValues.SetValues(current with { Rights = rights, Version = Guid.NewGuid() });
        Record(owner, name, rights == null ? "Delete role" : current == null ? "Create role" : "Edit role",
            previous,
            rights == null ? null : string.Join(", ", rights));
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return true;
    }

    public async Task<bool> AssignAsync(Owner owner, AssignmentEdit request, CancellationToken token)
    {
        var scope = owner.Workspace;
        var site = scope == Guid.Empty;
        if (site != (request.Draft == Guid.Empty) || string.IsNullOrWhiteSpace(request.Email) ||
            request.Role == "Admin" || request.Role == request.ExpectedRole) return false;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await CanManageAsync(owner, token)) return false;
        var normalized = request.Email.Trim().ToUpperInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalized && u.EmailConfirmed, token);
        if (user == null || user.Id == owner.Actor ||
            (site || scope == DemoUserSeed.Team) && DemoUserSeed.PublicAccount(user.Id)) return false;
        var action = "Site role";
        if (site)
        {
            if (request.Role != null && (!await db.Set<PermissionRole>().AnyAsync(r => r.Scope == scope && r.Name == request.Role, token) ||
                !await db.UserRoles.AnyAsync(r => r.UserId == user.Id && r.RoleId == "User", token) ||
                await WorkspaceAccess.SiteAdminAsync(db, user.Id, token))) return false;
        }
        else
        {
            if (!await db.Memberships.AnyAsync(m => m.SpaceId == scope && m.UserId == user.Id && m.Role != "Admin", token) ||
                request.Role != null && await WorkspaceAccess.RightsAsync(db, scope, request.Role, token) == null) return false;
            var title = await db.Set<DraftRow>().Where(d => d.WorkspaceId == scope && d.Id == request.Draft)
                .Select(d => d.Title).SingleOrDefaultAsync(token);
            if (title == null) return false;
            action = "Resume role / " + title;
        }
        var current = await db.Set<PermissionAssignment>().SingleOrDefaultAsync(a => a.Scope == scope &&
            a.UserId == user.Id && a.Draft == request.Draft, token);
        if (current?.Role != request.ExpectedRole) return false;
        if (current == null) db.Add(new PermissionAssignment(scope, user.Id, request.Draft, request.Role!));
        else if (request.Role == null) db.Remove(current);
        else db.Entry(current).Property(a => a.Role).CurrentValue = request.Role;
        Record(owner, user.Id, action, request.ExpectedRole, request.Role);
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return true;
    }
}
