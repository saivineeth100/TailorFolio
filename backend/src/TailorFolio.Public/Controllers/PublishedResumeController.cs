using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Distribution;

namespace TailorFolio.Public.Controllers;

[ApiController]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("v1/public/resume")]
public sealed class PublishedResumeController(IPublishedResume resume) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Read(CancellationToken token)
    {
        var bundle = await resume.ReadAsync(token);
        return bundle is null ? NotFound() : Content(bundle, "application/json");
    }
}
