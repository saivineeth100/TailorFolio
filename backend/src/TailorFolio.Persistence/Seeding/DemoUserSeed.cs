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
            ConcurrencyStamp = "a372dd27-2e48-40cc-8caf-1db262365e14",
            SecurityStamp = "752f2619-463b-423a-a10d-589628129832",
            PasswordHash = "AQAAAAIAAYagAAAAELYsRr8rmNCXqjI9je/TfR+yYRGmzhqgiO7ycdSonmt+xK9xCwdvJAkfnTYpsPqkDA=="
        });
        builder.Entity<IdentityUserRole<string>>().HasData(new IdentityUserRole<string> { UserId = id, RoleId = "User" });
        builder.Entity<Workspace>().HasData(new Workspace(Guid.Parse("11a4f616-a05c-48e5-86b8-33ed129ef220"), id, 1));
    }
}
