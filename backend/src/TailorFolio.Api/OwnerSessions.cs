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

    public async Task StartAsync(HttpContext http, IdentityUser account)
    {
        var expires = clock.GetUtcNow().AddHours(8);
        var session = new WebSession(Guid.NewGuid(), account.Id, expires);
        db.Sessions.Add(session);
        await db.SaveChangesAsync(http.RequestAborted);
        await http.SignInAsync(Scheme, await PrincipalAsync(account, session.Id),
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
        if (id is not null && Guid.TryParse(principal.FindFirstValue(SessionKey), out var key)
            && await db.Sessions.AnyAsync(s => s.Id == key && s.UserId == id && s.Expires > now, context.HttpContext.RequestAborted)
            && await users.FindByIdAsync(id) is { EmailConfirmed: true } account
            && account.SecurityStamp == principal.FindFirstValue("stamp")
            && !await users.IsLockedOutAsync(account))
        {
            context.ReplacePrincipal(await PrincipalAsync(account, key));
            return;
        }
        context.RejectPrincipal();
    }

    private async Task<ClaimsPrincipal> PrincipalAsync(IdentityUser account, Guid key)
    {
        var identity = new ClaimsIdentity(Scheme);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, account.Id));
        identity.AddClaim(new Claim(SessionKey, key.ToString()));
        identity.AddClaim(new Claim("stamp", account.SecurityStamp!));
        foreach (var role in await users.GetRolesAsync(account))
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, role));
            if (role == "User") identity.AddClaim(new Claim("scope", ListComponents.ReadScope));
        }
        return new ClaimsPrincipal(identity);
    }
}
