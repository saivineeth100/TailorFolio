using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Matching;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[Route("/v1/workspaces/{workspace:guid}/context")]
public sealed class ContextController(IMatchingContext context) : ControllerBase
{
    public sealed record Undo(Guid RequestId, int ExpectedVersion);

    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");

    [HttpGet("jobs")]
    public async Task<IActionResult> Jobs(Guid workspace, Guid? after, CancellationToken token) =>
        Read(await context.ListAsync(Current(workspace), after, token));

    [HttpGet("jobs/{id:guid}")]
    public async Task<IActionResult> Details(Guid workspace, Guid id, CancellationToken token) =>
        Read(await context.JobAsync(Current(workspace), id, token));

    public sealed record Interpretation(int DescriptionVersion, Requirement[]? Criteria);

    [HttpPost("jobs/{id:guid}/requirements")]
    public async Task<ActionResult<RequirementReview>> Requirements(Guid workspace, Guid id,
        Interpretation request, [FromServices] InterpretRequirements service, CancellationToken token)
    {
        var job = await context.JobAsync(Current(workspace), id, token);
        if (job is null) return NotFound();
        if (job.Version != request.DescriptionVersion) return StatusCode(StatusCodes.Status412PreconditionFailed);
        var review = await service.InterpretAsync(job, request.Criteria, token);
        return review is null ? UnprocessableEntity() : Ok(review);
    }

    [HttpPost("jobs/{id:guid}/evidence/search")]
    public async Task<ActionResult<SearchResult>> Search(Guid workspace, Guid id, SearchRequest request,
        [FromServices] IEvidenceSearch search, CancellationToken token)
    {
        var result = await search.SearchAsync(Current(workspace), id, request, token);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("jobs")]
    public async Task<IActionResult> SaveJob(Guid workspace, Edit<Job> edit, CancellationToken token) =>
        Saved(await context.SaveJobAsync(Current(workspace), edit, token));

    [HttpGet("evidence")]
    public async Task<IActionResult> Settings(Guid workspace, CancellationToken token) =>
        Read(await context.SettingsAsync(Current(workspace), token));

    [HttpPost("evidence")]
    public async Task<IActionResult> SaveEvidence(Guid workspace, Edit<Evidence> edit, CancellationToken token) =>
        Saved(await context.SaveEvidenceAsync(Current(workspace), edit, token));

    [HttpGet("vocabulary")]
    public async Task<IActionResult> VocabularySnapshot(Guid workspace, CancellationToken token) =>
        Read(await context.VocabularyAsync(Current(workspace), token));

    [HttpPost("preview")]
    public async Task<IActionResult> Preview(Guid workspace, Vocabulary proposed, CancellationToken token) =>
        Read(await context.PreviewAsync(Current(workspace), proposed, token));

    [HttpPost("apply")]
    public async Task<IActionResult> Apply(Guid workspace, Edit<Vocabulary> edit, CancellationToken token) =>
        Saved(await context.ApplyAsync(Current(workspace), edit, token));

    [HttpGet("preview-undo")]
    public async Task<IActionResult> PreviewUndo(Guid workspace, CancellationToken token) =>
        Read(await context.PreviewUndoAsync(Current(workspace), token));

    [HttpPost("undo")]
    public async Task<IActionResult> Restore(Guid workspace, Undo edit, CancellationToken token) =>
        Saved(await context.UndoAsync(Current(workspace), edit.RequestId, edit.ExpectedVersion, token));

    private IActionResult Read(object? value) => value is null ? NotFound() : Ok(value);

    private IActionResult Saved(WriteResult result) => result.Error switch
    {
        null => Ok(result),
        "NOT_FOUND" => NotFound(),
        "KEY_REUSED" => Conflict(),
        "VERSION_MISMATCH" => StatusCode(StatusCodes.Status412PreconditionFailed),
        _ => UnprocessableEntity()
    };
}
