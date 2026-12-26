using System.ComponentModel;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;
using TailorFolio.Contracts.Catalog;

namespace TailorFolio.Mcp.Tools;

[McpServerToolType]
public sealed class CatalogTools
{
    [McpServerTool(Name = "list_components", ReadOnly = true, UseStructuredContent = true)]
    [Description("List supported built-in and authorized workspace resume component versions.")]
    public static async Task<ComponentList> ListAsync(ListComponents query, IHttpContextAccessor accessor, CancellationToken cancellationToken)
    {
        if (!await Registration.CanListAsync(accessor.HttpContext, cancellationToken))
            throw new UnauthorizedAccessException();
        var caller = accessor.HttpContext?.Features.Get<Delegation>() ?? throw new UnauthorizedAccessException();
        var result = await ProjectAsync(query, cancellationToken, caller.Owner);
        if (!await Registration.CanListAsync(accessor.HttpContext, cancellationToken))
            throw new UnauthorizedAccessException();
        return result;
    }

    public static async Task<ComponentList> ProjectAsync(ListComponents query, CancellationToken cancellationToken, Owner? owner = null)
    {
        var components = await query.ExecuteAsync(owner?.Actor, owner?.Workspace, cancellationToken);
        return new ComponentList(components.Select(component => new ComponentVersion(component.Key.Id, component.Key.Version)
        {
            Definition = component.Definition
        }).ToArray());
    }
}
