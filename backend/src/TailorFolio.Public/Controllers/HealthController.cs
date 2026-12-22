using Microsoft.AspNetCore.Mvc;

namespace TailorFolio.Public.Controllers;

[ApiController]
[Microsoft.AspNetCore.Authorization.AllowAnonymous]
[Route("health/live")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public NoContentResult Live() => NoContent();
}
