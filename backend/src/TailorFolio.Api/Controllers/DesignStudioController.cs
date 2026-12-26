using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("/v1/workspaces/{workspace:guid}/design-studio")]
public sealed class DesignStudioController(IDesignStudio studio) : ControllerBase
{
    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");

    [HttpGet("library")]
    public async Task<ActionResult<StudioLibrary>> Library(Guid workspace, CancellationToken token) =>
        await studio.LibraryAsync(Current(workspace), token) is { } library ? Ok(library) : NotFound();

    [HttpGet("drafts/{draft:guid}")]
    public async Task<ActionResult<StudioDraft>> Open(Guid workspace, Guid draft, CancellationToken token) =>
        Respond(await studio.OpenAsync(Current(workspace), draft, token));

    [HttpPost("drafts/{draft:guid}/preview")]
    [RequestSizeLimit(524_288)]
    public async Task<ActionResult<DocumentPreview>> Preview(Guid workspace, Guid draft, StudioCandidate request, CancellationToken token) =>
        Respond(await studio.PreviewCandidateAsync(Current(workspace), draft, request, token));

    [HttpPost("drafts/{draft:guid}/layout")]
    [RequestSizeLimit(524_288)]
    public async Task<ActionResult<StudioLayout>> Apply(Guid workspace, Guid draft, ApplyStudioTemplate request, CancellationToken token) =>
        Respond(await studio.ApplyTemplateAsync(Current(workspace), draft, request, token));

    [HttpPost("drafts/{draft:guid}/templates/{id:guid}")]
    [RequestSizeLimit(524_288)]
    public async Task<ActionResult<StudioTemplate>> SaveTemplate(Guid workspace, Guid draft, Guid id, SaveStudioTemplate request,
        CancellationToken token) => Respond(await studio.SaveTemplateAsync(Current(workspace), draft, id, request, token));

    [HttpPost("themes/{id:guid}")]
    [RequestSizeLimit(8192)]
    public async Task<ActionResult<StudioTheme>> SaveTheme(Guid workspace, Guid id, SaveStudioTheme request, CancellationToken token) =>
        Respond(await studio.SaveThemeAsync(Current(workspace), id, request, token));

    private ActionResult<T> Respond<T>(StudioResult<T> result) where T : class =>
        result.Value is { } value ? Ok(value) : Problem(statusCode: result.Error switch
        {
            "NOT_FOUND" => 404,
            "KEY_REUSED" => 409,
            "VERSION_MISMATCH" => 412,
            _ => 422
        }, extensions: new Dictionary<string, object?> { ["code"] = result.Error });
}
