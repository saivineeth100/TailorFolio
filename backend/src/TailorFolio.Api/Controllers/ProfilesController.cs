using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Profiles;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[Route("/v1/workspaces/{workspace:guid}/profile")]
public sealed class ProfilesController(IProfiles profiles) : ControllerBase
{
    public sealed record Page(string OwnerId, IReadOnlyList<ProfileEntry> Entries, Guid? Next);

    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");

    [HttpGet]
    public async Task<ActionResult<Page>> Read(Guid workspace, Guid? after, CancellationToken token)
    {
        var owner = Current(workspace);
        var entries = await profiles.ReadAsync(owner, ProfileView.Editor, after, token);
        return entries is null ? NotFound() : new Page(owner.Actor, entries,
            entries.Count == IProfiles.PageSize ? entries[^1].Id : null);
    }

    [HttpPost]
    public async Task<ActionResult<SavedProfile>> Save(Guid workspace, ProfileEdit edit, CancellationToken token)
    {
        var result = await profiles.SaveAsync(Current(workspace), edit, token);
        if (result.Saved is { } saved) return saved;
        return Problem(statusCode: result.Error switch
        {
            "NOT_FOUND" => 404,
            "KEY_REUSED" => 409,
            "VERSION_MISMATCH" => 412,
            "INVALID_FIELD" or "INVALID_PARENT" or "INVALID_RECORD" => 422,
            _ => 500
        }, extensions: new Dictionary<string, object?> { ["code"] = result.Error });
    }
}
