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
    [HttpGet("/v1/public/shares/{reference}")]
    public async Task<IActionResult> Read(string reference, CancellationToken token)
    {
        PreventDisclosure();
        var bundle = await distributions.ReadAsync(reference, token);
        return bundle is null ? NotFound() : Content(bundle, "application/json");
    }

    [HttpGet("/v1/public/shares/{reference}/pdf")]
    public async Task<ActionResult<RecipientPdfAccess>> ReadPdfAccess(string reference, CancellationToken token)
    {
        PreventDisclosure();
        var access = await distributions.ReadPdfAccessAsync(reference, token);
        return access is null ? NotFound() : Ok(access);
    }

    [HttpGet("/viewer/{reference}/file")]
    public async Task<IActionResult> ReadPdf(string reference, CancellationToken token)
    {
        PreventDisclosure();
        var pdf = await distributions.ReadPdfAsync(reference, download: false, token);
        return pdf is null ? NotFound() : File(pdf, "application/pdf", enableRangeProcessing: true);
    }

    [HttpGet("/viewer/{reference}/download")]
    public async Task<IActionResult> DownloadPdf(string reference, CancellationToken token)
    {
        PreventDisclosure();
        var pdf = await distributions.ReadPdfAsync(reference, download: true, token);
        return pdf is null ? NotFound() : File(pdf, "application/pdf", "resume.pdf");
    }

    [HttpGet("/l/{reference}")]
    public async Task<IActionResult> ResolveLink(string reference, CancellationToken token)
    {
        PreventDisclosure();
        var destination = await distributions.ResolveLinkAsync(reference, token);
        return destination is null ? NotFound() : Redirect(destination);
    }

    private void PreventDisclosure()
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }
}
