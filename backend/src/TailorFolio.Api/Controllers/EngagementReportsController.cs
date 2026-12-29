using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Engagement;
using TailorFolio.Application.Operations;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("/v1/workspaces/{workspace:guid}/revisions/{revision:guid}/engagement")]
public sealed class EngagementReportsController(IEngagementReports reports) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<EngagementReport>> Read(Guid workspace, Guid revision, [FromQuery] DateOnly from,
        [FromQuery] DateOnly until, CancellationToken token, string timeZone = "UTC", Guid? distribution = null,
        Guid? occurrence = null, EngagementClass? linkClassification = null)
    {
        if (EngagementWindow.Resolve(from, until, timeZone) is not { } window ||
            occurrence.HasValue && !distribution.HasValue ||
            linkClassification is { } classification && (!Enum.IsDefined(classification) || classification == EngagementClass.Excluded))
            return Problem(statusCode: 422, title: "Invalid engagement report filters");

        var owner = new Owner(User.FindFirstValue(ClaimTypes.NameIdentifier)!, workspace, "web");
        var result = await reports.ReadAsync(owner, new EngagementQuery(revision, distribution, occurrence, linkClassification, window), token);
        if (result.TooLarge) return Problem(statusCode: 422, title: "Engagement report exceeds the query limit",
            detail: "Select a single distribution or an earlier report end date.");
        return result.Report is { } report ? Ok(report) : NotFound();
    }
}
