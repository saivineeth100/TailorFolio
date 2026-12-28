using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using TailorFolio.Application.Catalog;

namespace TailorFolio.Mcp.Tools;

internal static class CatalogResources
{
    private const string Catalog = "tailorfolio://catalog/components";
    private const string Json = "application/json";
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web);

    internal static async ValueTask<ListResourcesResult> ListAsync(RequestContext<ListResourcesRequestParams> request,
        CancellationToken token) => new()
        {
            Resources = await CatalogTools.CanListAsync(Discovery.Http(request), token)
            ? [new Resource { Uri = Catalog, Name = "components", MimeType = Json }]
            : []
        };

    internal static async ValueTask<ListResourceTemplatesResult> TemplatesAsync(
        RequestContext<ListResourceTemplatesRequestParams> request, CancellationToken token) => new()
        {
            ResourceTemplates = await CatalogTools.CanListAsync(Discovery.Http(request), token)
            ? [new ResourceTemplate { UriTemplate = Catalog + "/{id}/{version}", Name = "component", MimeType = Json }]
            : []
        };

    internal static async ValueTask<ReadResourceResult> ReadAsync(RequestContext<ReadResourceRequestParams> request,
        CancellationToken token)
    {
        var uri = request.Params?.Uri;
        if (uri is null || (uri != Catalog && !uri.StartsWith(Catalog + "/", StringComparison.Ordinal)))
            throw Missing();

        var http = Discovery.Http(request);
        if (http is null) throw Missing();
        var query = http.RequestServices.GetRequiredService<ListComponents>();
        var listing = await CatalogTools.ReadAsync(query, http, token) ?? throw Missing();
        object response = listing;
        if (uri != Catalog)
        {
            var parts = uri[(Catalog.Length + 1)..].Split('/');
            if (parts is not [var id, var number] ||
                !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var version) ||
                version.ToString(CultureInfo.InvariantCulture) != number)
                throw Missing();
            response = listing.Items.SingleOrDefault(item => item.Id == id && item.Version == version)
                ?? throw Missing();
        }
        return new ReadResourceResult
        {
            Contents = [new TextResourceContents { Uri = uri, MimeType = Json, Text = JsonSerializer.Serialize(response, Wire) }]
        };
    }

    private static McpProtocolException Missing() => new("Resource unavailable.", McpErrorCode.InvalidParams);
}
