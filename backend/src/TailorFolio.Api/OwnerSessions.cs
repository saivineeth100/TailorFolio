using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TailorFolio.Application.Catalog;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Api;

public sealed class OwnerSessions(AccountContext db, UserManager<IdentityUser> users, TimeProvider clock)
{
    private static readonly string Scheme = IdentityConstants.ApplicationScheme;
    private const string SessionKey = "session_id";

    public async Task<bool> LoginAsync(HttpContext http, string email, string password)
    {
        var account = await users.FindByEmailAsync(email);
        if (account is not { EmailConfirmed: true } || await users.IsLockedOutAsync(account)) return false;
        if (!await users.CheckPasswordAsync(account, password))
        {
            await users.AccessFailedAsync(account);
            return false;
        }
        if (!(await users.ResetAccessFailedCountAsync(account)).Succeeded) return false;
        await StartAsync(http, account);
        return true;
    }

    private async Task StartAsync(HttpContext http, IdentityUser account)
    {
        var expires = clock.GetUtcNow().AddHours(8);
        var session = new WebSession(Guid.NewGuid(), account.Id, expires);
        db.Sessions.Add(session);
        await db.SaveChangesAsync(http.RequestAborted);
        await http.SignInAsync(Scheme, Principal(account, session.Id, await users.GetRolesAsync(account)),
            new AuthenticationProperties { ExpiresUtc = expires, AllowRefresh = false });
    }

    public async Task EndAsync(HttpContext http)
    {
        var id = Guid.Parse(http.User.FindFirstValue(SessionKey)!);
        await db.Sessions.Where(s => s.Id == id).ExecuteDeleteAsync(http.RequestAborted);
        await http.SignOutAsync(Scheme);
    }

    public async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal!;
        var id = users.GetUserId(principal);
        var now = clock.GetUtcNow();
        if (id is null || !Guid.TryParse(principal.FindFirstValue(SessionKey), out var key) ||
            principal.FindFirstValue("stamp") is not { Length: > 0 } stamp)
        {
            context.RejectPrincipal();
            return;
        }

        // Read the session, user and live roles in one database snapshot on every cookie request.
        var current = await db.Users.AsNoTracking()
            .Where(user => user.Id == id && user.EmailConfirmed && user.SecurityStamp == stamp &&
                db.Sessions.Any(s => s.Id == key && s.UserId == user.Id && s.Expires > now))
            .Select(user => new
            {
                Account = user,
                Roles = (from grant in db.UserRoles
                         join role in db.Roles on grant.RoleId equals role.Id
                         where grant.UserId == user.Id && role.Name != null
                         select role.Name).ToArray()
            }).SingleOrDefaultAsync(context.HttpContext.RequestAborted);
        if (current is null || await users.IsLockedOutAsync(current.Account))
        {
            context.RejectPrincipal();
            return;
        }
        context.ReplacePrincipal(Principal(current.Account, key, current.Roles));
    }

    private static ClaimsPrincipal Principal(IdentityUser account, Guid key, IEnumerable<string> roles)
    {
        var identity = new ClaimsIdentity(Scheme);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, account.Id));
        identity.AddClaim(new Claim(SessionKey, key.ToString()));
        identity.AddClaim(new Claim("stamp", account.SecurityStamp!));
        foreach (var role in roles)
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, role));
            if (role == "User") identity.AddClaim(new Claim("scope", ListComponents.ReadScope));
        }
        return new ClaimsPrincipal(identity);
    }
}
