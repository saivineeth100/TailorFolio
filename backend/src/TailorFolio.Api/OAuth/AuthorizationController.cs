using System.Collections.Immutable;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;
using TailorFolio.Mcp;
using TailorFolio.Persistence.Operations;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace TailorFolio.Api.OAuth;

[AllowAnonymous, ApiExplorerSettings(IgnoreApi = true)]
public sealed class AuthorizationController(OwnerSessions sessions, WorkspaceDirectory directory, IGrants grants,
    UserManager<IdentityUser> users, ResourceServer server, TimeProvider clock) : Controller
{
    private const string Scheme = OpenIddictServerAspNetCoreDefaults.AuthenticationScheme;
    private const string AuthorizePath = "/oauth/authorize";
    private const string Catalog = "catalog.read";

    public sealed record LoginPage(string ReturnUrl, bool Failed);
    public sealed record Choice(Space Space, Grant? Grant, Permission[] Permissions)
    {
        public bool CatalogOnly => IsCatalog(Permissions);
        public string Key => Space.Id + "/" + Grant?.Id;
    }
    public sealed record ConsentPage(string Account, string Client, string Callback, bool Offline, List<Choice> Choices);

    private static bool IsCatalog(Permission[] permissions) => permissions is [var only] && only == Permission.Catalog;

    [HttpGet("/oauth/connections")]
    public async Task<IActionResult> Connections(CancellationToken token)
    {
        if (users.GetUserId(User) is not { } actor || !User.IsInRole("User"))
            return View("Login", new LoginPage("/oauth/connections", false));
        var connections = new List<Choice>();
        foreach (var space in await directory.ListAsync(actor, token))
        {
            var rows = await grants.ListAsync(new(actor, space.Id, "web"), token);
            foreach (var grant in rows ?? [])
                if (grant.Revoked == null && grant.Consent.Expires > clock.GetUtcNow())
                    connections.Add(new(space, grant, grant.Consent.Permissions));
        }
        return View(connections);
    }

    [HttpPost("/oauth/connections")]
    public async Task<IActionResult> Revoke([FromForm] Guid workspace, [FromForm] Guid grant, CancellationToken token)
    {
        if (users.GetUserId(User) is not { } actor || !User.IsInRole("User") ||
            !await grants.RevokeAsync(new(actor, workspace, "web"), grant, token)) return NotFound();
        return LocalRedirect("/oauth/connections");
    }

    [HttpPost("/oauth/login")]
    public async Task<IActionResult> Login([FromForm] string returnUrl, [FromForm] string email, [FromForm] string password)
    {
        if (!Url.IsLocalUrl(returnUrl) || returnUrl != "/oauth/connections" && !returnUrl.StartsWith(AuthorizePath + "?", StringComparison.Ordinal))
            return BadRequest();
        if (!string.IsNullOrEmpty(email) && !string.IsNullOrEmpty(password) &&
            await sessions.LoginAsync(HttpContext, email, password)) return LocalRedirect(returnUrl);
        return View("Login", new LoginPage(returnUrl, true));
    }

    [HttpGet(AuthorizePath), HttpPost(AuthorizePath)]
    public async Task<IActionResult> Authorize(CancellationToken token)
    {
        var request = HttpContext.GetOpenIddictServerRequest()!;
        if (request.HasScope(Scopes.OpenId) || request.GetResources().Length > 1)
            return Reject(Errors.InvalidRequest);
        if (request.HasPromptValue(PromptValues.None)) return Reject(Errors.InteractionRequired);
        var post = HttpMethods.IsPost(Request.Method);
        if (users.GetUserId(User) is not { } actor)
            return post ? Reject(Errors.LoginRequired) : View("Login", new LoginPage(AuthorizePath + Request.QueryString, false));
        if (!User.IsInRole("User") || post && Request.Form["decision"] != "allow")
            return Reject(Errors.AccessDenied);

        var scopes = request.GetScopes();
        if (scopes.IsEmpty) scopes = [Catalog];
        var client = request.ClientId!;
        var choices = new List<Choice>();
        foreach (var space in await directory.ListAsync(actor, token))
        {
            var active = await grants.ForClientAsync(new(actor, space.Id, "web"), client, token);
            if (scopes.Contains(Catalog))
            {
                // Older connections may have several equivalent approvals. Keep all revocable
                // in connection settings but offer just the longest-lived exact match here.
                var catalog = active.FirstOrDefault(g => IsCatalog(g.Consent.Permissions));
                choices.Add(new(space, catalog, [Permission.Catalog]));
            }
            foreach (var grant in active)
            {
                var permissions = grant.Consent.Permissions.Where(p => Discovery.Actions.Contains(p.Action) &&
                    scopes.Contains(Permission.ScopeFor(p.Action)!)).ToArray();
                if (permissions.Length == 0 || IsCatalog(permissions)) continue;
                choices.Add(new(space, grant, permissions));
            }
        }

        if (!post)
            return View("Consent", new ConsentPage((await users.GetUserAsync(User))!.Email!, client,
                request.RedirectUri!, scopes.Contains(Scopes.OfflineAccess), choices));

        // Resolve the selection again against the authenticated account, client and requested scopes.
        var choice = choices.SingleOrDefault(c => c.Key == Request.Form["choice"].ToString());
        if (choice is null) return Reject(Errors.AccessDenied);
        var selected = choice.Grant ?? await grants.ConnectCatalogAsync(new(actor, choice.Space.Id, "web"), client, token);
        if (selected is null || selected.Revoked != null) return Reject(Errors.AccessDenied);

        var principal = new ClaimsPrincipal(new ClaimsIdentity(Scheme));
        principal.SetClaim(Claims.Subject, actor)
            .SetClaim("workspace_id", choice.Space.Id.ToString())
            .SetClaim("grant_id", selected.Id.ToString())
            .SetClaim("grant_version", selected.Version.ToString(CultureInfo.InvariantCulture))
            .SetClaim("grant_until", selected.Consent.Expires.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))
            .SetClaim("owner_stamp", User.FindFirstValue("stamp"))
            .SetScopes(scopes.Where(scope => scope == Scopes.OfflineAccess ||
                choice.Permissions.Any(p => Permission.ScopeFor(p.Action) == scope)).ToImmutableArray())
            .SetResources(server.Audience);
        principal.SetDestinations(claim => claim.Type is Claims.Subject or "workspace_id" or "grant_id" or "grant_version"
            ? [Destinations.AccessToken] : []);
        return SignIn(principal, Scheme);
    }

    [IgnoreAntiforgeryToken, HttpPost("/oauth/token")]
    public async Task<IActionResult> Exchange(CancellationToken token)
    {
        var request = HttpContext.GetOpenIddictServerRequest()!;
        var principal = (await HttpContext.AuthenticateAsync(Scheme)).Principal;
        if (principal?.GetClaim(Claims.Subject) is not { } actor ||
            !Guid.TryParse(principal.GetClaim("workspace_id"), out var workspace) ||
            !Guid.TryParse(principal.GetClaim("grant_id"), out var grant) ||
            !int.TryParse(principal.GetClaim("grant_version"), out var version) ||
            !long.TryParse(principal.GetClaim("grant_until"), out var until) ||
            await users.FindByIdAsync(actor) is not { } account || account.SecurityStamp != principal.GetClaim("owner_stamp"))
            return Reject(Errors.InvalidGrant);

        var scopes = principal.GetScopes();
        if (request.GetResources().Length > 1) return Reject(Errors.InvalidTarget);
        if (request.GetScopes() is { Length: > 0 } requested)
        {
            if (!requested.All(scopes.Contains)) return Reject(Errors.InvalidScope);
            principal.SetScopes(scopes = requested);
        }
        var expires = DateTimeOffset.FromUnixTimeSeconds(until);
        var caller = new Delegation(new(actor, workspace, request.ClientId!), grant, version, expires, [.. scopes]);
        if ((await grants.DiscoverAsync(caller, Discovery.Actions, token)).Count == 0) return Reject(Errors.InvalidGrant);
        var remaining = expires - clock.GetUtcNow();
        if (remaining <= TimeSpan.Zero) return Reject(Errors.InvalidGrant);
        principal.SetRefreshTokenLifetime(remaining);
        if (remaining < McpIssuer.AccessLifetime) principal.SetAccessTokenLifetime(remaining);
        return SignIn(principal, Scheme);
    }

    private ForbidResult Reject(string error) => Forbid(new AuthenticationProperties(new Dictionary<string, string?>
    {
        [OpenIddictServerAspNetCoreConstants.Properties.Error] = error
    }), Scheme);
}
