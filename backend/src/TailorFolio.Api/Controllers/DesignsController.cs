using System.ComponentModel.DataAnnotations;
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
        var keys = await query.ExecuteAsync(cancellationToken);
        return new ComponentList(keys.Select(key => new ComponentVersion(key.Id, key.Version)).ToArray());
    }
}
