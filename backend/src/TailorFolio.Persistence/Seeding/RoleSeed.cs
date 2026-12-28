using Microsoft.AspNetCore.Identity;

namespace TailorFolio.Persistence.Seeding;

internal static class RoleSeed
{
    internal static void Configure(ModelBuilder builder)
    {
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
}
