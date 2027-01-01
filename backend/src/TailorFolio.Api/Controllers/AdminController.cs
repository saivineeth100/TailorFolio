using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Seeding;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "Admin,User")]
[Route("v1/admin/users")]
public sealed class AdminController(AccountContext db, UserManager<IdentityUser> users, TimeProvider clock, WorkspaceDirectory directory) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken token)
    {
        if (!User.IsInRole("Admin") && !(await directory.SiteRightsAsync(users.GetUserId(User)!, token)).Contains("Directory")) return Forbid();
        var now = clock.GetUtcNow();
        return Ok(await db.Users.OrderBy(u => u.Id).Select(u => new
        {
            u.Id,
            u.Email,
            u.EmailConfirmed,
            demo = DemoUserSeed.PublicAccount(u.Id),
            locked = u.LockoutEnd > now,
            roles = db.UserRoles.Where(r => r.UserId == u.Id).Select(r => r.RoleId).ToArray()
        }).ToArrayAsync(token));
    }

    [HttpPut("{id}/roles/{role}")]
    [HttpDelete("{id}/roles/{role}")]
    public async Task<IActionResult> Change(string id, string role, CancellationToken token)
    {
        var actor = users.GetUserId(User)!;
        var assign = HttpMethods.IsPut(Request.Method);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var now = clock.GetUtcNow();
        var admins = await db.LockActiveAdminsAsync(now, token);
        var status = StatusCodes.Status204NoContent;
        var administrator = await admins.ContainsAsync(actor, token);
        if (!administrator && (role != "User" || id == actor || DemoUserSeed.PublicAccount(id) ||
            await db.UserRoles.AnyAsync(r => r.UserId == id && r.RoleId == "Admin", token) ||
            !(await directory.AssignedRightsAsync(actor, token)).Contains("ManageUsers"))) return Forbid();
        else if (role is not ("Admin" or "User") || id.Length > 64) status = StatusCodes.Status400BadRequest;
        else if (assign && (actor == id || (role == "Admin" && DemoUserSeed.PublicAccount(id)))) status = StatusCodes.Status403Forbidden;
        else if (await users.FindByIdAsync(id) is not { EmailConfirmed: true } target) status = StatusCodes.Status404NotFound;
        else if (!assign && role == "Admin" && !await admins.AnyAsync(key => key != id, token))
            status = StatusCodes.Status409Conflict;
        else if (await users.IsInRoleAsync(target, role) != assign)
        {
            var result = assign ? await users.AddToRoleAsync(target, role) : await users.RemoveFromRoleAsync(target, role);
            if (!result.Succeeded) return Conflict();
            if (role == "User" && !assign || role == "Admin" && assign)
                await directory.ClearSiteAssignmentAsync(actor, id, token);
        }
        db.RoleChanges.Add(new RoleChange(Guid.NewGuid(), actor, Guid.TryParse(id, out _) ? id : "invalid",
            role is "Admin" or "User" ? role : "invalid", assign, status == 204, now));
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return StatusCode(status);
    }
}
