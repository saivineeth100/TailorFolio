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

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<DistributionReference>> Revoke(Guid workspace, Guid id, CancellationToken token)
    {
        var result = await distributions.RevokeAsync(Current(workspace), id, token);
        return result is null ? NotFound() : Ok(result);
    }

    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");
}
