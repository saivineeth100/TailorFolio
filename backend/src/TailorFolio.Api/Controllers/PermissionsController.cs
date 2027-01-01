using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User,Admin")]
[Route("v1/admin/permissions")]
[Route("v1/workspaces/{workspace:guid}/permissions")]
public sealed class PermissionsController(WorkspaceDirectory directory) : ControllerBase
{
    private Owner Current(Guid? workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace ?? Guid.Empty, "web");

    [HttpGet]
    public async Task<IActionResult> Read([FromRoute] Guid? workspace, CancellationToken token) =>
        workspace != Guid.Empty && await directory.PermissionsAsync(Current(workspace), token) is { } view ? Ok(view) : NotFound();

    [HttpPut("roles")]
    public async Task<IActionResult> Role([FromRoute] Guid? workspace, RoleEdit request, CancellationToken token) =>
        workspace != Guid.Empty && await directory.EditRoleAsync(Current(workspace), request, token) ? NoContent() : Conflict();

    [HttpPut("assignments")]
    public async Task<IActionResult> Assign([FromRoute] Guid? workspace, AssignmentEdit request, CancellationToken token) =>
        workspace != Guid.Empty && await directory.AssignAsync(Current(workspace), request, token) ? NoContent() : Conflict();
}
