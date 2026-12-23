using System.ComponentModel;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;
using TailorFolio.Application.Catalog;
using TailorFolio.Contracts.Catalog;

namespace TailorFolio.Mcp.Tools;

[McpServerToolType]
public sealed class CatalogTools
{
    [McpServerTool(Name = "list_components", ReadOnly = true, UseStructuredContent = true)]
    [Description("List supported built-in resume component IDs and versions.")]
    public static async Task<ComponentList> ListAsync(ListComponents query, IHttpContextAccessor accessor, CancellationToken cancellationToken)
    {
        if (!await Registration.CanListAsync(accessor.HttpContext, cancellationToken))
            throw new UnauthorizedAccessException();
        var result = await ProjectAsync(query, cancellationToken);
        if (!await Registration.CanListAsync(accessor.HttpContext, cancellationToken))
            throw new UnauthorizedAccessException();
        return result;
    }

    public static async Task<ComponentList> ProjectAsync(ListComponents query, CancellationToken cancellationToken)
    {
        var keys = await query.ExecuteAsync(cancellationToken);
        return new ComponentList(keys.Select(key => new ComponentVersion(key.Id, key.Version)).ToArray());
    }
}
