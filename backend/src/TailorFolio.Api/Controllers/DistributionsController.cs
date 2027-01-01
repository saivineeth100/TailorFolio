using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Operations;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("/v1/workspaces/{workspace:guid}/distributions")]
public sealed class DistributionsController(IDistributions distributions) : ControllerBase
{
    [HttpGet("/v1/measurement-policy")]
    public IActionResult Policy([FromServices] MeasurementPolicy policy, [FromServices] DistributionLinkOrigin origin) =>
        Ok(new { policy.Available, policy.Automatic, PdfLinks = policy.Automatic && origin.Value is not null });

    [HttpPost]
    public async Task<ActionResult<DistributionReference>> Create(Guid workspace, CreateDistribution request, CancellationToken token)
    {
        var result = await distributions.CreateAsync(Current(workspace), request, token);
        return result.Saved is { } saved ? Ok(saved) : Problem(statusCode: result.Error switch
        {
            "NOT_FOUND" => 404,
            "KEY_REUSED" => 409,
            _ => 422
        }, extensions: new Dictionary<string, object?> { ["code"] = result.Error });
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DistributionReference>>> List(Guid workspace, Guid revision, CancellationToken token, Guid? after = null)
    {
        var result = await distributions.ListAsync(Current(workspace), revision, token, after);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{id:guid}/links")]
    public async Task<ActionResult<IReadOnlyList<DistributionLink>>> Links(Guid workspace, Guid id, CancellationToken token)
    {
        var links = await distributions.ReadLinksAsync(Current(workspace), id, token);
        return links is null ? NotFound() : Ok(links);
    }

    [HttpDelete("{id:guid}/links/{occurrence:guid}")]
    public async Task<IActionResult> DisableLink(Guid workspace, Guid id, Guid occurrence, CancellationToken token) =>
        await distributions.DisableLinkAsync(Current(workspace), id, occurrence, token) ? NoContent() : NotFound();

    [HttpGet("{id:guid}/measurement")]
    public async Task<ActionResult<MeasurementState>> Measurement(Guid workspace, Guid id, CancellationToken token)
    {
        var state = await distributions.ReadMeasurementAsync(Current(workspace), id, token);
        return state is null ? NotFound() : Ok(state);
    }

    [HttpDelete("{id:guid}/measurement")]
    public async Task<ActionResult<MeasurementState>> DisableMeasurement(Guid workspace, Guid id, CancellationToken token)
    {
        var state = await distributions.DisableMeasurementAsync(Current(workspace), id, token);
        return state is null ? NotFound() : Ok(state);
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<DistributionReference>> Revoke(Guid workspace, Guid id, CancellationToken token)
    {
        var result = await distributions.RevokeAsync(Current(workspace), id, token);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("{id:guid}/pdf")]
    public async Task<ActionResult<DistributionPdf>> RenderPdf(Guid workspace, Guid id, CancellationToken token)
    {
        var result = await distributions.RenderPdfAsync(Current(workspace), id, token);
        if (result.Pdf is { } pdf) return Ok(pdf);
        return result.Error == "NOT_FOUND" ? NotFound() : Problem(statusCode: 503,
            extensions: new Dictionary<string, object?> { ["code"] = result.Error });
    }

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> DownloadPdf(Guid workspace, Guid id, CancellationToken token)
    {
        var pdf = await distributions.ReadOwnerPdfAsync(Current(workspace), id, token);
        return pdf is null ? NotFound() : File(pdf, "application/pdf", "resume.pdf");
    }

    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");
}
