using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[Route("/v1/workspaces/{workspace:guid}/resumes/{id:guid}/design")]
public sealed class DraftDesignsController(IDraftDesigns designs) : ControllerBase
{
    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");

    [HttpGet]
    public async Task<ActionResult<DraftDesignSnapshot>> Read(Guid workspace, Guid id, int? version, CancellationToken token)
    {
        var result = await designs.ReadDesignAsync(Current(workspace), id, version, token);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    [RequestSizeLimit(524_288)]
    public async Task<ActionResult<DraftDesignVersion>> Save(Guid workspace, Guid id, SaveDraftDesign request, CancellationToken token)
    {
        var result = await designs.SaveDesignAsync(Current(workspace), id, request, token);
        return result.Saved is { } saved ? Ok(saved) : Problem(statusCode: result.Error switch
        {
            "NOT_FOUND" => 404,
            "KEY_REUSED" => 409,
            "VERSION_MISMATCH" => 412,
            _ => 422
        }, extensions: new Dictionary<string, object?> { ["code"] = result.Error });
    }
}
