using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("/v1/workspaces/{workspace:guid}/resumes")]
public sealed class DraftsController(IDrafts drafts) : ControllerBase
{
    public sealed record Page(IReadOnlyList<DraftSummary> Drafts, Guid? Next);

    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");

    [HttpGet]
    public async Task<ActionResult<Page>> List(Guid workspace, Guid? after, CancellationToken token)
    {
        var page = await drafts.ListAsync(Current(workspace), after, token);
        return page is null ? NotFound() : new Page(page, page.Count == IDrafts.PageSize ? page[^1].Id : null);
    }

    [HttpPost]
    public async Task<ActionResult<DraftReference>> Create(Guid workspace, CreateDraft request, CancellationToken token) =>
        Saved(await drafts.CreateAsync(Current(workspace), request, token));

    [HttpPost("{id:guid}/fork")]
    public async Task<ActionResult<DraftReference>> Fork(Guid workspace, Guid id, ForkDraft request, CancellationToken token) =>
        Saved(await drafts.ForkAsync(Current(workspace), id, request, token));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DraftSnapshot>> Read(Guid workspace, Guid id, CancellationToken token)
    {
        var draft = await drafts.ReadAsync(Current(workspace), id, token);
        return draft is null ? NotFound() : Ok(draft);
    }

    [HttpGet("{id:guid}/compare/{other:guid}")]
    public async Task<ActionResult<DraftComparison>> Compare(Guid workspace, Guid id, Guid other, CancellationToken token)
    {
        var comparison = await drafts.CompareAsync(Current(workspace), id, other, token);
        return comparison is null ? NotFound() : Ok(comparison);
    }

    private ActionResult<DraftReference> Saved(DraftResult result) => result.Saved is { } saved
        ? Ok(saved)
        : Problem(statusCode: result.Error switch
        {
            "NOT_FOUND" or "SOURCE_UNAVAILABLE" => 404,
            "KEY_REUSED" => 409,
            "VERSION_MISMATCH" => 412,
            "INVALID_DRAFT" => 422,
            _ => 500
        }, extensions: new Dictionary<string, object?> { ["code"] = result.Error });
}
