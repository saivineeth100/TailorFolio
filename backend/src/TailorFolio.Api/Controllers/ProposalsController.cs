using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Proposals;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("/v1/workspaces/{workspace:guid}/resumes/{draft:guid}/suggestions")]
public sealed class ProposalsController(ProposalWorkflow workflow, IProposalStore store) : ControllerBase
{
    private Owner Current(Guid workspace) => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");

    [HttpPost]
    public async Task<ActionResult<ProposalReview>> Generate(Guid workspace, Guid draft, RequestProposal request,
        CancellationToken token) => ReviewResult(await workflow.SubmitAsync(new(Current(workspace)), draft, request, token));

    [HttpGet("{proposal:guid}")]
    public async Task<ActionResult<ProposalReview>> Review(Guid workspace, Guid draft, Guid proposal, CancellationToken token) =>
        ReviewResult(await store.ReviewAsync(Current(workspace), draft, proposal, token));

    [HttpPost("{proposal:guid}/decision")]
    public async Task<ActionResult<ProposalDecision>> Decide(Guid workspace, Guid draft, Guid proposal, DecideProposal request,
        CancellationToken token)
    {
        var result = await store.DecideAsync(Current(workspace), draft, proposal, request, token);
        return result.Error is { } error ? Failure(error) : Ok(result);
    }

    private ActionResult<ProposalReview> ReviewResult(ProposalResult result) => result.Error is { } error
        ? Failure(error)
        : Ok(result.Proposal);

    private ObjectResult Failure(string error) => Problem(statusCode: error switch
    {
        "NOT_FOUND" => 404,
        "KEY_REUSED" or "REVIEW_REQUIRED" or "INVALID_DECISION" => 409,
        "VERSION_MISMATCH" => 412,
        "INVALID_PROPOSAL" or "INSUFFICIENT_SOURCE" => 422,
        "INVALID_PROVIDER_RESPONSE" => 502,
        "PROVIDER_TIMEOUT" => 504,
        _ => 500
    }, extensions: new Dictionary<string, object?> { ["code"] = error });
}
