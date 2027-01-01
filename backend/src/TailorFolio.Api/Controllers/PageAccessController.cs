using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Route("v1/access")]
[Authorize(Policy = "OwnerSession")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PageAccessController : ControllerBase
{
    [HttpGet("editor")]
    [Authorize(Roles = "User")]
    public IActionResult Editor() => NoContent();

    [HttpGet("admin")]
    [Authorize(Roles = "Admin,User")]
    public async Task<IActionResult> Admin([FromServices] WorkspaceDirectory directory, CancellationToken token) =>
        User.IsInRole("Admin") || (await directory.SiteRightsAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, token)).Length > 0
            ? NoContent() : Forbid();
}
