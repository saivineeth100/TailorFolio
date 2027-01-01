using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Distribution;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Seeding;

namespace TailorFolio.Persistence.Operations;

public sealed record Space(Guid Id, string Name, string Role, bool Owned, int PolicyVersion, bool CanDelete, AccessMap Access);
public sealed record Member(string Email, string Role, bool Fixed);
public sealed record SavedVersion(Guid Id, Guid Draft, string Title, int Number, string? Name, int DraftVersion,
    int DesignVersion, DateTimeOffset Created, int ActiveLinks, int Links, bool Published);

public sealed partial class WorkspaceDirectory(AccountContext db, TimeProvider clock)
{
    public async Task<Space[]> ListAsync(string actor, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetOwnerAsync(actor, token);
        var memberships = await db.Memberships.AsNoTracking().Where(m => m.UserId == actor)
            .ToDictionaryAsync(m => m.SpaceId, m => m.Role, token);
        if (await WorkspaceAccess.SiteAdminAsync(db, actor, token)) memberships[DemoUserSeed.Team] = "Admin";
        var ids = memberships.Keys.ToArray();
        if (ids.Length > 0)
            await db.SetScopeAsync("app.member_ids", string.Join(",", ids), token);
        var rows = await db.Workspaces.AsNoTracking().Where(w => w.DeletedAt == null && (w.OwnerId == actor || ids.Contains(w.Id)))
            .OrderBy(w => w.Name != null).ThenBy(w => w.Id != DemoUserSeed.Team).ThenBy(w => w.Name).ThenBy(w => w.Id).ToArrayAsync(token);
        var ownsSeveral = rows.Count(w => w.OwnerId == actor) > 1;
        var roles = await db.Set<PermissionRole>().Where(r => ids.Contains(r.Scope)).ToArrayAsync(token);
        var overrides = await db.Set<PermissionAssignment>().Where(a => a.UserId == actor && ids.Contains(a.Scope)).ToArrayAsync(token);
        return rows.Select(w =>
        {
            var role = w.OwnerId == actor ? "Admin" : memberships[w.Id];
            string[] Rights(string name) => WorkspaceAccess.BuiltIn(name) ??
                roles.FirstOrDefault(r => r.Scope == w.Id && r.Name == name)?.Rights ?? [];
            var access = new AccessMap(Rights(role), role == "Admin" ? [] : overrides.Where(a => a.Scope == w.Id)
                .ToDictionary(a => a.Draft, a => Rights(a.Role)));
            return new Space(w.Id, DisplayName(w), role, w.OwnerId == actor, w.PolicyVersion,
                w.OwnerId == actor && CanDelete(actor, w.Id, ownsSeveral), access);
        }).ToArray();
    }

    private static bool ValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 80 && !name.Any(char.IsControl);

    // Public members always have the fixed studio. Other accounts must keep one owned workspace.
    private static bool CanDelete(string actor, Guid id, bool ownsSeveral) =>
        id != DemoUserSeed.Team && (ownsSeveral || actor is DemoUserSeed.Editor or DemoUserSeed.Reviewer or DemoUserSeed.Viewer);

    private static string DisplayName(Workspace space) => space.Name ?? "Personal workspace";

    public async Task<bool> RenameAsync(Owner owner, string name, string expectedName, CancellationToken token)
    {
        if (!ValidName(name)) return false;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var space = await ManageAsync(owner, token);
        if (space == null || DisplayName(space) != expectedName) return false;
        var updated = await db.Workspaces.Where(w => w.Id == space.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(w => w.Name, name.Trim()), token);
        if (updated != 1) return false;
        await tx.CommitAsync(token);
        return true;
    }

    public async Task<bool> DeleteAsync(Owner owner, string expectedName, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var space = await ManageAsync(owner, token);
        if (space == null || space.OwnerId != owner.Actor || DisplayName(space) != expectedName) return false;
        var another = await db.Workspaces.AnyAsync(w => w.OwnerId == owner.Actor && w.Id != space.Id && w.DeletedAt == null, token);
        if (!CanDelete(owner.Actor, space.Id, another)) return false;
        // A public homepage may only be replaced through the existing approval flow.
        if (await db.Set<RevisionRow>().AnyAsync(r => r.WorkspaceId == space.Id &&
            db.Set<PublishedResume>().Any(p => p.RevisionId == r.Id), token)) return false;
        var now = clock.GetUtcNow();
        await db.Set<DistributionRow>().Where(s => s.WorkspaceId == space.Id && s.RevokedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(s => s.RevokedAt, now), token);
        var updated = await db.Workspaces.Where(w => w.Id == space.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(w => w.DeletedAt, now), token);
        if (updated != 1) return false;
        await tx.CommitAsync(token);
        return true;
    }

    public async Task<Space?> CreateAsync(string actor, string name, CancellationToken token)
    {
        if (!ValidName(name)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetOwnerAsync(actor, token);
        await db.LockOwnerAsync(actor, token);
        if (!await db.UserRoles.AnyAsync(r => r.UserId == actor && r.RoleId == "User", token) ||
            await db.Workspaces.CountAsync(w => w.OwnerId == actor && w.DeletedAt == null, token) >= 50) return null;
        var row = new Workspace(Guid.NewGuid(), actor, 1) { Name = name.Trim() };
        db.Workspaces.Add(row);
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new(row.Id, row.Name, "Admin", true, 1, true, new(WorkspaceAccess.BuiltIn("Admin")!, []));
    }

    private async Task<Workspace?> ManageAsync(Owner owner, CancellationToken token)
    {
        await db.SetOwnerAsync(owner.Actor, token);
        var workspace = await OperationsStore.AuthorizeAsync(db, owner, clock, token, Capability.Manage);
        if (workspace != null) await db.SetScopeAsync("app.manage_space", owner.Workspace.ToString(), token);
        return workspace;
    }

    public async Task<Member[]?> MembersAsync(Owner owner, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var space = await ManageAsync(owner, token);
        if (space is null) return null;
        var members = await (from member in db.Memberships
                             join user in db.Users on member.UserId equals user.Id
                             where member.SpaceId == space.Id
                             orderby user.Email
                             select new { user.Id, user.Email, member.Role }).ToArrayAsync(token);
        var email = await db.Users.Where(u => u.Id == space.OwnerId).Select(u => u.Email).SingleAsync(token);
        return [new(email!, "Admin", true), .. members.Select(m =>
            new Member(m.Email!, m.Role, m.Id == owner.Actor || space.Id == DemoUserSeed.Team && DemoUserSeed.PublicAccount(m.Id)))];
    }

    public async Task<bool> ChangeAsync(Owner owner, string email, string? role, string? expectedRole, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var space = await ManageAsync(owner, token);
        if (space is null) return false;
        if (role != null && await WorkspaceAccess.RightsAsync(db, owner.Workspace, role, token) == null) return false;
        var normalized = email.Trim().ToUpperInvariant();
        var id = await db.Users.Where(u => u.NormalizedEmail == normalized && u.EmailConfirmed &&
            db.UserRoles.Any(r => r.UserId == u.Id && r.RoleId == "User")).Select(u => u.Id).SingleOrDefaultAsync(token);
        if (id is null || id == space.OwnerId || id == owner.Actor || space.Id == DemoUserSeed.Team && DemoUserSeed.PublicAccount(id)) return false;
        var current = await db.Memberships.SingleOrDefaultAsync(m => m.SpaceId == owner.Workspace && m.UserId == id, token);
        if (current?.Role != expectedRole || role == expectedRole) return false;
        // A demotion or removal must never leave a draft grant behind.
        var cleared = await db.Set<PermissionAssignment>().Where(a => a.Scope == owner.Workspace && a.UserId == id)
            .ExecuteDeleteAsync(token);
        Record(owner, id, cleared == 0 ? "Workspace role" : $"Workspace role (cleared {cleared} overrides)", expectedRole, role);
        if (current == null)
        {
            if (role == null) return false;
            db.Memberships.Add(new(owner.Workspace, id, role));
        }
        else if (role == null) db.Memberships.Remove(current);
        else db.Entry(current).Property(m => m.Role).CurrentValue = role;
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return true;
    }

    public async Task<SavedVersion[]?> LibraryAsync(Owner owner, bool sharing, Guid? after, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return null;
        var access = await WorkspaceAccess.MapAsync(db, owner, token);
        var defaultShare = access.Allows(Capability.Share);
        var exceptions = access.Overrides.Keys.Where(id => access.Allows(Capability.Share, id) != defaultShare).ToArray();
        if (sharing && !defaultShare && exceptions.Length == 0) return null;
        var rows = db.Set<RevisionRow>().AsNoTracking().Where(r => r.WorkspaceId == owner.Workspace);
        if (after is { } id)
        {
            var cursor = await rows.Where(r => r.Id == id).Select(r => (DateTimeOffset?)r.Created).SingleOrDefaultAsync(token);
            if (!cursor.HasValue) return null;
            rows = rows.Where(r => r.Created < cursor || r.Created == cursor && r.Id.CompareTo(id) > 0);
        }
        var links = db.Set<DistributionRow>().Where(s => s.WorkspaceId == owner.Workspace && !s.PrivateExport);
        var now = clock.GetUtcNow();
        if (sharing) rows = rows.Where(r => defaultShare != exceptions.Contains(r.DraftId) && links.Any(s => s.Revision == r.Id));
        return await (from r in rows
                      join d in db.Set<DraftRow>() on new { r.WorkspaceId, r.DraftId } equals new { d.WorkspaceId, DraftId = d.Id }
                      orderby r.Created descending, r.Id
                      select new SavedVersion(r.Id, r.DraftId, d.Title, r.Number, r.Name, r.DraftVersion, r.DesignVersion,
                          r.Created,
                          defaultShare != exceptions.Contains(r.DraftId) ? links.Count(s => s.Revision == r.Id && s.RevokedAt == null && s.ExpiresAt > now) : 0,
                          defaultShare != exceptions.Contains(r.DraftId) ? links.Count(s => s.Revision == r.Id) : 0, db.Set<PublishedResume>().Any(p => p.RevisionId == r.Id)))
            .Take(50).ToArrayAsync(token);
    }
}
