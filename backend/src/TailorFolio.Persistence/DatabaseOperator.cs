using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using TailorFolio.Persistence.Distribution;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Seeding;

namespace TailorFolio.Persistence;

/// <summary>Offline operations on an already migrated account database. Never registered for HTTP.</summary>
public sealed class DatabaseOperator(AccountContext db)
{
    public async Task<bool> BootstrapAdminAsync(Guid account, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        // Serialize against every assignment, even when the existing admin is locked out.
        await db.LockMembershipAsync(token);
        var allowed = await AssignFirstAdminAsync(account.ToString(), token);
        await tx.CommitAsync(token);
        return allowed;
    }

    // Both operator paths hold the membership lock and commit the audit with the grant.
    internal async Task<bool> AssignFirstAdminAsync(string target, CancellationToken token)
    {
        var now = DateTimeOffset.UtcNow;
        var allowed = !DemoUserSeed.PublicAccount(target) &&
            !await db.UserRoles.AnyAsync(row => row.RoleId == "Admin", token) &&
            await db.Users.AnyAsync(user => user.Id == target && user.EmailConfirmed &&
                (user.LockoutEnd == null || user.LockoutEnd <= now), token);
        if (allowed)
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = target, RoleId = "Admin" });

        var actor = ((NpgsqlConnection)db.Database.GetDbConnection()).UserName
            ?? throw new InvalidOperationException("Missing operator identity.");
        db.RoleChanges.Add(new RoleChange(Guid.NewGuid(), actor, target, "Admin", true, allowed, now));
        await db.SaveChangesAsync(token);
        return allowed;
    }

    public async Task<bool> PublishAsync(Guid account, Guid revision, CancellationToken token)
    {
        var owner = account.ToString();
        if (owner == AccountContext.SharedEditorId) return false;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await db.SetOwnerAsync(owner, token);
        // Enforce ownership explicitly even for a database administrator who bypasses RLS.
        var bundle = await db.Set<RevisionRow>()
            .Where(row => row.Id == revision && db.Workspaces.Any(w => w.Id == row.WorkspaceId && w.OwnerId == owner && w.DeletedAt == null))
            .Select(row => row.Bundle).SingleOrDefaultAsync(token);
        if (bundle is null) return false;
        using var content = JsonDocument.Parse(bundle);
        if (!content.RootElement.TryGetProperty("formatVersion", out var version) ||
            version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var format) || format != 1)
            return false;

        var publication = Guid.NewGuid();
        var homepage = db.Set<PublishedResume>();
        var updated = await homepage.Where(row => row.Id == PublishedResume.Homepage)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Bundle, bundle)
                .SetProperty(row => row.RevisionId, revision).SetProperty(row => row.PublicationId, publication), token);
        if (updated == 0)
        {
            homepage.Add(new PublishedResume(PublishedResume.Homepage, bundle, revision, publication));
            await db.SaveChangesAsync(token);
        }
        await tx.CommitAsync(token);
        return true;
    }

    public Task<int> WithdrawAsync(CancellationToken token) =>
        db.Set<PublishedResume>().Where(row => row.Id == PublishedResume.Homepage).ExecuteDeleteAsync(token);
}
