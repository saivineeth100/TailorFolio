using Microsoft.AspNetCore.Mvc;

namespace TailorFolio.Public.Controllers;

[ApiController]
[Route("health/live")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public NoContentResult Live() => NoContent();
}
