using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Api.IntegrationTests;

/// <summary>Test host only. Exercise RLS before materializing a private value or processing a range.</summary>
[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[Route("v1/test-samples/{workspace:guid}")]
public sealed class PrivateSamplesController(AccountContext db) : ControllerBase
{
    [HttpGet("note")]
    public async Task<IActionResult> Note(Guid workspace, CancellationToken token) =>
        await LoadAsync(workspace, token) is { } note ? Ok(new { note }) : NotFound();

    [HttpGet("asset")]
    public async Task<IActionResult> Asset(Guid workspace, CancellationToken token) =>
        await LoadAsync(workspace, token) is { } note
            ? File(Encoding.UTF8.GetBytes(note), "application/octet-stream", enableRangeProcessing: true)
            : NotFound();

    private async Task<string?> LoadAsync(Guid workspace, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        await db.SetOwnerAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, token);
        // Deliberately rely on the workspace policy. A missing policy must fail the negative controls.
        return await (from space in db.Workspaces
                      join account in db.Users on space.OwnerId equals account.Id
                      where space.Id == workspace
                      select account.PhoneNumber).SingleOrDefaultAsync(token);
    }
}
