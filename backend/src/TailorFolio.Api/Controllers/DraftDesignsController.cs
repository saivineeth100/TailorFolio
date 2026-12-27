using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[Route("/v1/workspaces/{workspace:guid}/resumes/{id:guid}/design")]
public sealed class DraftDesignsController(IDraftDesigns designs) : ControllerBase
{
    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");

    [HttpGet]
    public async Task<ActionResult<DraftDesignSnapshot>> Read(Guid workspace, Guid id, int? version, CancellationToken token)
    {
        var result = await designs.ReadDesignAsync(Current(workspace), id, version, token);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("cover")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<DraftCover>> Cover(Guid workspace, Guid id,
        [FromServices] IDraftDocuments documents, CancellationToken token)
    {
        var cover = await documents.CoverAsync(Current(workspace), id, token);
        return cover is null ? NotFound() : Ok(cover);
    }

    [HttpGet("preview")]
    public async Task<ActionResult<DraftDocumentPreview>> Preview(Guid workspace, Guid id,
        [FromServices] IDraftDocuments documents, CancellationToken token)
    {
        var result = await documents.PreviewAsync(Current(workspace), id, token);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("preview/recipient")]
    public async Task<ActionResult<DocumentContent>> RecipientPreview(Guid workspace, Guid id,
        [FromServices] IDraftDocuments documents, CancellationToken token)
    {
        var result = await documents.PreviewAsync(Current(workspace), id, token);
        if (result is null) return NotFound();
        return result.Resolution.Preview is { } preview ? Ok(preview.Recipient) :
            Problem(statusCode: 422, extensions: new Dictionary<string, object?> { ["code"] = result.Resolution.Issue?.Code });
    }

    [HttpPost]
    [RequestSizeLimit(524_288)]
    public async Task<ActionResult<DraftDesignVersion>> Save(Guid workspace, Guid id, SaveDraftDesign request, CancellationToken token)
    {
        var result = await designs.SaveDesignAsync(Current(workspace), id, request, token);
        return result.Saved is { } saved ? Ok(saved) : Problem(statusCode: result.Error switch
        {
            "NOT_FOUND" => 404,
            "KEY_REUSED" => 409,
            "VERSION_MISMATCH" => 412,
            _ => 422
        }, extensions: new Dictionary<string, object?> { ["code"] = result.Error });
    }
}
