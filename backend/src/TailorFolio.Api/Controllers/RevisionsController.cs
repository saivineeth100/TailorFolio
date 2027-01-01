using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Distribution;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("/v1/workspaces/{workspace:guid}/resumes/{id:guid}/revisions")]
public sealed class RevisionsController(IDraftRevisions revisions, IOptions<JsonOptions> jsonOptions, DemoPublication demo) : ControllerBase
{
    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");

    public sealed record PublishRequest(Guid? ExpectedPublication);

    [HttpGet("homepage")]
    public async Task<ActionResult<HomepageState>> Homepage(Guid workspace, Guid id,
        [FromServices] IHomepagePublisher publisher, CancellationToken token)
    {
        if (!User.IsInRole("Admin") && !demo.Allows(Current(workspace).Actor, workspace)) return Forbid();
        var state = await publisher.StateAsync(Current(workspace), id, token);
        return state is null ? NotFound() : Ok(state);
    }

    [HttpPost("{revision:guid}/homepage")]
    public async Task<ActionResult<HomepageState>> Publish(Guid workspace, Guid id, Guid revision, PublishRequest request,
        [FromServices] IHomepagePublisher publisher, CancellationToken token)
    {
        if (!User.IsInRole("Admin") && !demo.Allows(Current(workspace).Actor, workspace)) return Forbid();
        var state = await publisher.PublishAsync(Current(workspace), id, revision, request.ExpectedPublication, token);
        return state is null ? Conflict() : Ok(state);
    }

    [HttpPost("review")]
    [RequestSizeLimit(128 * 1024)]
    public async Task<ActionResult<RevisionReview>> Review(Guid workspace, Guid id, ReviewRevision request, CancellationToken token)
    {
        var result = await revisions.ReviewAsync(Current(workspace), id, request, token);
        return result is null ? NotFound() : Document(result);
    }

    [HttpPost]
    [RequestSizeLimit(128 * 1024)]
    public async Task<ActionResult<RevisionSummary>> Freeze(Guid workspace, Guid id, FreezeRevision request, CancellationToken token)
    {
        var result = await revisions.FreezeAsync(Current(workspace), id, request, token);
        return result.Saved is { } saved ? Ok(saved) : Failure(result.Error);
    }

    [HttpPost("{revision:guid}/name")]
    [RequestSizeLimit(4096)]
    public async Task<ActionResult<RevisionSummary>> Rename(Guid workspace, Guid id, Guid revision, RenameRevision request,
        CancellationToken token)
    {
        var result = await revisions.RenameAsync(Current(workspace), id, revision, request, token);
        return result.Saved is { } saved ? Ok(saved) : Failure(result.Error);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RevisionSummary>>> List(Guid workspace, Guid id, int? before, CancellationToken token)
    {
        var result = await revisions.ListRevisionsAsync(Current(workspace), id, before, token);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{revision:guid}/recipient")]
    public async Task<ActionResult<RevisionBundle>> Recipient(Guid workspace, Guid id, Guid revision, CancellationToken token)
    {
        var result = await revisions.ReadBundleAsync(Current(workspace), id, revision, token);
        return result is null ? NotFound() : Document(result);
    }

    [HttpPost("{revision:guid}/restore-preview")]
    [RequestSizeLimit(128 * 1024)]
    public async Task<ActionResult<RevisionRestorePreview>> PreviewRestore(Guid workspace, Guid id, Guid revision,
        PreviewRevisionRestore request, CancellationToken token)
    {
        var result = await revisions.PreviewRestoreAsync(Current(workspace), id, revision, request, token);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("{revision:guid}/restore")]
    [RequestSizeLimit(128 * 1024)]
    public async Task<ActionResult<DraftReference>> Restore(Guid workspace, Guid id, Guid revision, RestoreRevision request,
        CancellationToken token)
    {
        var result = await revisions.RestoreAsync(Current(workspace), id, revision, request, token);
        return result.Saved is { } saved ? Ok(saved) : Failure(result.Error);
    }

    [HttpGet("/v1/workspaces/{workspace:guid}/profile/{record:guid}/revision-impact")]
    public async Task<ActionResult<IReadOnlyList<RevisionImpact>>> Impact(Guid workspace, Guid record, Guid? after, CancellationToken token)
    {
        var result = await revisions.ImpactAsync(Current(workspace), record, after, token);
        return result is null ? NotFound() : Ok(result);
    }

    private JsonResult Document<T>(T result) =>
        new(result, new JsonSerializerOptions(jsonOptions.Value.JsonSerializerOptions)
        {
            // Each nested semantic element contributes an object and a children array.
            MaxDepth = 128
        });

    private ObjectResult Failure(string? error) => Problem(statusCode: error switch
    {
        "NOT_FOUND" => 404,
        "KEY_REUSED" => 409,
        "VERSION_MISMATCH" or "REVIEW_CHANGED" or "SOURCE_CHANGED" => 412,
        _ => 422
    }, extensions: new Dictionary<string, object?> { ["code"] = error });
}
