using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace TailorFolio.Persistence.Identity;

public sealed class AccountContext(DbContextOptions<AccountContext> options)
    : IdentityDbContext<IdentityUser>(options);
