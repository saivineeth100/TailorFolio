using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Operations;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("/v1/workspaces/{workspace:guid}/designs/{id:guid}/versions")]
public sealed class CustomComponentsController(ICustomComponents components) : ControllerBase
{
    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");

    [HttpGet("{version:int}")]
    public async Task<ActionResult<CustomComponentVersion>> Read(Guid workspace, Guid id, int version, CancellationToken token)
    {
        var result = await components.ReadAsync(Current(workspace), id, version, token);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    [RequestSizeLimit(65536)]
    public async Task<ActionResult<CustomComponentVersion>> Save(Guid workspace, Guid id, SaveComponentVersion request, CancellationToken token)
    {
        var result = await components.SaveAsync(Current(workspace), id, request, token);
        return result.Saved is { } saved ? Ok(saved) : Problem(statusCode: result.Error switch
        {
            "NOT_FOUND" => 404,
            "KEY_REUSED" => 409,
            "VERSION_MISMATCH" => 412,
            _ => 422
        }, extensions: new Dictionary<string, object?> { ["code"] = result.Error });
    }
}
