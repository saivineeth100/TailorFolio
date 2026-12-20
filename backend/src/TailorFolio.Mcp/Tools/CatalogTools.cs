using System.ComponentModel;
using ModelContextProtocol.Server;
using TailorFolio.Application.Catalog;
using TailorFolio.Contracts.Catalog;

namespace TailorFolio.Mcp.Tools;

[McpServerToolType]
public sealed class CatalogTools
{
    [McpServerTool(Name = "list_components", ReadOnly = true, UseStructuredContent = true)]
    [Description("List supported built-in resume component IDs and versions.")]
    public static async Task<ComponentList> ListAsync(ListComponents query, CancellationToken cancellationToken)
    {
        var keys = await query.ExecuteAsync(cancellationToken);
        return new ComponentList(keys.Select(key => new ComponentVersion(key.Id, key.Version)).ToArray());
    }
}
