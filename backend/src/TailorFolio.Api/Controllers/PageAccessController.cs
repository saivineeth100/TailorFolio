using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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
    [Authorize(Roles = "Admin")]
    public IActionResult Admin() => NoContent();
}
