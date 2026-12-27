using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Distribution;

namespace TailorFolio.Public.Controllers;

[ApiController]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("/r/{reference}")]
public sealed class RecipientDistributionController(IRecipientDistributions distributions) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Read(string reference, CancellationToken token)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        var bundle = await distributions.ReadAsync(reference, token);
        return bundle is null ? NotFound() : Content(bundle, "application/json");
    }
}
