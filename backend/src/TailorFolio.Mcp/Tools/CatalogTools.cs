using System.ComponentModel;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;
using TailorFolio.Contracts.Catalog;

namespace TailorFolio.Mcp.Tools;

[McpServerToolType]
public sealed class CatalogTools
{
    internal const string Name = "list_components";

    [McpServerTool(Name = Name, ReadOnly = true, UseStructuredContent = true)]
    [Description("List supported built-in and authorized workspace resume component versions.")]
    public static async Task<ComponentList> ListAsync(ListComponents query, IHttpContextAccessor accessor, CancellationToken cancellationToken) =>
        await ReadAsync(query, accessor.HttpContext, cancellationToken) ?? throw new McpException("NOT_FOUND");

    internal static async Task<bool> CanListAsync(HttpContext? http, CancellationToken token) =>
        http?.Features.Get<Delegation>() is { } caller &&
        await http.RequestServices.GetRequiredService<IGrants>().AllowsAsync(caller, [new(Permission.Catalog)], token);

    internal static async Task<ComponentList?> ReadAsync(ListComponents query, HttpContext? http, CancellationToken token)
    {
        if (http?.Features.Get<Delegation>() is not { } caller || !await CanListAsync(http, token))
            return null;
        var result = await ProjectAsync(query, token, caller.Owner);
        return await CanListAsync(http, token) ? result : null;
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
