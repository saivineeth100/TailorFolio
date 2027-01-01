using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TailorFolio.Application;
using TailorFolio.Persistence.Distribution;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Seeding;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Route("v1/auth")]
[Authorize(Policy = "OwnerSession")]
public sealed class AccountController(UserManager<IdentityUser> users, AccountContext db, OwnerSessions sessions,
    IAccountMail mail, ILogger<AccountController> log) : ControllerBase
{
    public sealed record Credentials([EmailAddress] string Email, [Required] string Password);
    public sealed record Address([EmailAddress] string Email);
    public sealed record Verification([EmailAddress] string Email, [Required] string Code);
    public sealed record Reset([EmailAddress] string Email, [Required] string Code, [Required] string Password);

    [AllowAnonymous, HttpGet("csrf")]
    public IActionResult Csrf([FromServices] IAntiforgery protection) =>
        Ok(new { token = protection.GetAndStoreTokens(HttpContext).RequestToken });

    [AllowAnonymous, HttpPost("register")]
    public async Task<IActionResult> Register(Credentials input, CancellationToken token)
    {
        var account = new IdentityUser(input.Email) { Email = input.Email };
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var result = await users.CreateAsync(account, input.Password);
        if (!result.Succeeded)
        {
            return result.Errors.Any(error => error.Code.StartsWith("Password", StringComparison.Ordinal))
                ? BadRequest() : Accepted();
        }
        if (!(await users.AddToRoleAsync(account, "User")).Succeeded) return Problem();
        await db.SetOwnerAsync(account.Id, token);
        db.Workspaces.Add(new Workspace(Guid.NewGuid(), account.Id, 1));
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        await DeliverAsync(account, false, token);
        return Accepted();
    }

    [AllowAnonymous, HttpPost("verify-email")]
    public async Task<IActionResult> Verify(Verification input)
    {
        var account = await users.FindByEmailAsync(input.Email);
        return account is { EmailConfirmed: false } && (await users.ConfirmEmailAsync(account, input.Code)).Succeeded
            ? NoContent() : BadRequest();
    }

    [AllowAnonymous, HttpPost("login")]
    public async Task<IActionResult> Login(Credentials input)
    {
        var account = await users.FindByEmailAsync(input.Email);
        if (account is not { EmailConfirmed: true } || await users.IsLockedOutAsync(account)) return Unauthorized();
        if (!await users.CheckPasswordAsync(account, input.Password))
        {
            await users.AccessFailedAsync(account);
            return Unauthorized();
        }
        if (!(await users.ResetAccessFailedCountAsync(account)).Succeeded) return Unauthorized();
        await sessions.StartAsync(HttpContext, account);
        return NoContent();
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await sessions.EndAsync(HttpContext);
        return NoContent();
    }

    [AllowAnonymous, HttpPost("forgot-password")]
    public async Task<IActionResult> Forgot(Address input, CancellationToken token)
    {
        // The public demo address is a login identifier, not a recovery mailbox.
        if (await users.FindByEmailAsync(input.Email) is { } account && !DemoUserSeed.PublicAccount(account.Id))
            await DeliverAsync(account, account.EmailConfirmed, token);
        return Accepted();
    }

    private async Task DeliverAsync(IdentityUser account, bool reset, CancellationToken token)
    {
        var code = reset ? await users.GeneratePasswordResetTokenAsync(account)
            : await users.GenerateEmailConfirmationTokenAsync(account);
        try
        {
            await mail.SendAsync(account.Email!, reset ? "reset-password" : "verify-email", code, token);
        }
        catch (SmtpException)
        {
            log.LogError("Account mail delivery failed.");
        }
    }

    [AllowAnonymous, HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(Reset input)
    {
        var account = await users.FindByEmailAsync(input.Email);
        return account is { EmailConfirmed: true } && !DemoUserSeed.PublicAccount(account.Id)
            && (await users.ResetPasswordAsync(account, input.Code, input.Password)).Succeeded
            ? NoContent() : BadRequest();
    }

    [HttpGet("session")]
    public async Task<IActionResult> Session([FromServices] WorkspaceDirectory directory, CancellationToken token) => Ok(new
    {
        userId = users.GetUserId(User),
        siteRights = await directory.SiteRightsAsync(users.GetUserId(User)!, token),
        roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value)
    });

    [Authorize(Roles = "User")]
    [HttpGet("/v1/workspaces/{id:guid}")]
    [HttpGet("/v1/workspaces/current")]
    public async Task<IActionResult> WorkspaceInfo([FromRoute] Guid? id, [FromServices] WorkspaceDirectory directory,
        [FromServices] DemoPublication demo, CancellationToken token)
    {
        var spaces = await directory.ListAsync(users.GetUserId(User)!, token);
        var workspace = spaces.FirstOrDefault(w => id == null || w.Id == id);
        return workspace is null ? NotFound() : Ok(new
        {
            workspace.Id,
            workspace.PolicyVersion,
            spaces = spaces.Select(s => new
            {
                s.Id,
                s.Name,
                s.Role,
                s.Owned,
                s.CanDelete,
                s.Access,
                canPublish = s.Role == "Admin" && (User.IsInRole("Admin") || demo.Allows(users.GetUserId(User)!, s.Id))
            })
        });
    }
}
