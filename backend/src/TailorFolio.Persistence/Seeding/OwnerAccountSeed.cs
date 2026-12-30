using Microsoft.AspNetCore.Identity;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Seeding;

/// <summary>One-time, offline provisioning for two operator-verified addresses on a migrated installation.</summary>
public sealed class OwnerAccountSeed(AccountContext db, UserManager<IdentityUser> users)
{
    public async Task<bool> CreateAsync(string adminEmail, string adminPassword, string editorEmail,
        string editorPassword, CancellationToken token)
    {
        if (adminPassword.Length < 16 || editorPassword.Length < 16 || adminPassword == editorPassword ||
            string.Equals(adminEmail, editorEmail, StringComparison.OrdinalIgnoreCase))
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await db.LockMembershipAsync(token);
        if (await db.UserRoles.AnyAsync(row => row.RoleId == "Admin", token)) return false;

        var admin = await CreateOwnerAsync(adminEmail, adminPassword, token);
        if (admin is null || await CreateOwnerAsync(editorEmail, editorPassword, token) is null) return false;
        if (!await new DatabaseOperator(db).AssignFirstAdminAsync(admin.Id, token)) return false;
        await transaction.CommitAsync(token);
        return true;
    }

    private async Task<IdentityUser?> CreateOwnerAsync(string email, string password, CancellationToken token)
    {
        var account = new IdentityUser(email) { Email = email, EmailConfirmed = true };
        if (!(await users.CreateAsync(account, password)).Succeeded ||
            !(await users.AddToRoleAsync(account, "User")).Succeeded) return null;

        await db.SetOwnerAsync(account.Id, token);
        db.Workspaces.Add(new Workspace(Guid.NewGuid(), account.Id, 1));
        await db.SaveChangesAsync(token);
        return account;
    }
}
