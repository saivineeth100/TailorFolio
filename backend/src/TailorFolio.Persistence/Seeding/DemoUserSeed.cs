using Microsoft.AspNetCore.Identity;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Seeding;

internal static class DemoUserSeed
{
    // Fixed Identity values keep the model stable across builds. This public login has no admin privileges.
    internal static void Configure(ModelBuilder builder)
    {
        const string email = "demo@user.com";
        const string id = AccountContext.SharedEditorId;
        builder.Entity<IdentityUser>().HasData(new IdentityUser(email)
        {
            Id = id,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(),
            EmailConfirmed = true,
            LockoutEnabled = true,
            ConcurrencyStamp = "d6e25877-9d30-4cfc-9272-722ff3c91ed7",
            SecurityStamp = "850da588-cbb5-48d5-a603-ba5ae84e2860",
            PasswordHash = "AQAAAAIAAYagAAAAEDj3585YNc1Re/Xmo9lIBM8i85lujMy+heAQ3xwMgtQrjlo9FDo4i99k6n4/vYacPw=="
        });
        builder.Entity<IdentityUserRole<string>>().HasData(new IdentityUserRole<string> { UserId = id, RoleId = "User" });
        builder.Entity<Workspace>().HasData(new Workspace(Guid.Parse("11a4f616-a05c-48e5-86b8-33ed129ef220"), id, 1));
    }
}
