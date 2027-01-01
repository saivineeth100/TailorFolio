using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[Route("v1/workspaces")]
public sealed class WorkspacesController(WorkspaceDirectory directory) : ControllerBase
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private Owner Current(Guid id) => new(Actor, id, "web");
    public sealed record CreateSpace([Required, MaxLength(80)] string Name);
    public sealed record RenameSpace([Required, MaxLength(80)] string Name, [Required, MaxLength(80)] string ExpectedName);
    public sealed record DeleteSpace([Required, MaxLength(80)] string ExpectedName);
    public sealed record Membership([Required, EmailAddress] string Email, string? Role, string? ExpectedRole);

    [HttpGet]
    public Task<Space[]> List(CancellationToken token) => directory.ListAsync(Actor, token);

    [HttpPost]
    public async Task<IActionResult> Create(CreateSpace request, CancellationToken token) =>
        await directory.CreateAsync(Actor, request.Name, token) is { } space ? Ok(space) : BadRequest();

    [HttpPut("{workspace:guid}")]
    public async Task<IActionResult> Rename(Guid workspace, RenameSpace request, CancellationToken token) =>
        await directory.RenameAsync(Current(workspace), request.Name, request.ExpectedName, token) ? NoContent() : Conflict();

    [HttpDelete("{workspace:guid}")]
    public async Task<IActionResult> Delete(Guid workspace, [FromBody] DeleteSpace request, CancellationToken token) =>
        await directory.DeleteAsync(Current(workspace), request.ExpectedName, token) ? NoContent() : Conflict();

    [HttpGet("{workspace:guid}/members")]
    public async Task<IActionResult> Members(Guid workspace, CancellationToken token) =>
        await directory.MembersAsync(Current(workspace), token) is { } members ? Ok(members) : NotFound();

    [HttpPost("{workspace:guid}/members")]
    public async Task<IActionResult> Change(Guid workspace, Membership request, CancellationToken token) =>
        await directory.ChangeAsync(Current(workspace), request.Email, request.Role, request.ExpectedRole, token)
            ? NoContent() : Conflict();

    [HttpGet("{workspace:guid}/library")]
    public async Task<IActionResult> Library(Guid workspace, bool sharing, Guid? after, CancellationToken token) =>
        await directory.LibraryAsync(Current(workspace), sharing, after, token) is { } items ? Ok(items) : NotFound();
}
