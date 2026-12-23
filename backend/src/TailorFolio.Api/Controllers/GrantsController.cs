using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[Route("/v1/workspaces/{workspace:guid}/grants")]
public sealed class GrantsController(IGrants grants) : ControllerBase
{
    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");

    [HttpGet]
    public async Task<IActionResult> List(Guid workspace, CancellationToken token) =>
        await grants.ListAsync(Current(workspace), token) is { } list ? Ok(list) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Approve(Guid workspace, Consent consent, CancellationToken token) =>
        await grants.ApproveAsync(Current(workspace), consent, token) is { } grant ? Ok(grant) : UnprocessableEntity();

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid workspace, Guid id, CancellationToken token) =>
        await grants.RevokeAsync(Current(workspace), id, token) ? NoContent() : NotFound();
}
