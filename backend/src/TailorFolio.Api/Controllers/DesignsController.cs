using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Catalog;
using TailorFolio.Contracts.Catalog;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Route("v1/designs")]
[Authorize(Policy = ListComponents.ReadScope)]
public sealed class DesignsController(ListComponents query) : ControllerBase
{
    [HttpGet]
    public async Task<ComponentList> List(
        [FromQuery, Required, AllowedValues("component")] string kind,
        CancellationToken cancellationToken)
    {
        var components = await query.ExecuteAsync(ControllerContext.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier),
            workspace: null, cancellationToken);
        return new ComponentList(components.Select(component => new ComponentVersion(component.Key.Id, component.Key.Version)
        {
            Definition = component.Definition
        }).ToArray());
    }
}
