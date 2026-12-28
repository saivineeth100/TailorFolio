using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using TailorFolio.Application.Grants;
using TailorFolio.Mcp.Tools;

namespace TailorFolio.Mcp;

internal static class Discovery
{
    internal const string ExplainEvidence = "review_missing_evidence";

    internal static readonly IReadOnlySet<string> Actions = new HashSet<string>(StringComparer.Ordinal)
    {
        CatalogTools.Name, TailoringTools.Search, TailoringTools.Tailor,
        DraftTools.Create, DraftTools.Read, DraftTools.Recover, DraftTools.Fork, DraftTools.Arrange,
        DraftTools.ReadDesign, DraftTools.Validate
    };

    internal static string[] Scopes { get; } = Actions.Select(Permission.ScopeFor)
        .OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

    internal static async Task<IReadOnlyList<string>> ActionsAsync(HttpContext? http, CancellationToken token) =>
        http?.Features.Get<Delegation>() is { } caller
            ? await http.RequestServices.GetRequiredService<IGrants>().DiscoverAsync(caller, Actions, token)
            : [];

    internal static HttpContext? Http(MessageContext context) =>
        context.Services?.GetRequiredService<IHttpContextAccessor>().HttpContext;

    internal static McpRequestHandler<ListToolsRequestParams, ListToolsResult> Tools(
        McpRequestHandler<ListToolsRequestParams, ListToolsResult> next) => async (request, token) =>
        {
            var available = await ActionsAsync(Http(request), token);
            var listed = await next(request, token);
            listed.Tools = listed.Tools.Where(tool => available.Contains(tool.Name)).ToList();
            return listed;
        };

    internal static async ValueTask<ListPromptsResult> PromptsAsync(RequestContext<ListPromptsRequestParams> request,
        CancellationToken token) => new()
        {
            Prompts = (await ActionsAsync(Http(request), token)).Contains(TailoringTools.Search)
            ? [new Prompt
            {
                Name = ExplainEvidence,
                Title = "Review missing evidence",
                Description = "Explain evidence gaps and uncertainty for an authorized application."
            }]
            : []
        };

    internal static async ValueTask<GetPromptResult> PromptAsync(RequestContext<GetPromptRequestParams> request,
        CancellationToken token)
    {
        if (request.Params?.Name != ExplainEvidence ||
            !(await ActionsAsync(Http(request), token)).Contains(TailoringTools.Search))
            throw new McpProtocolException("Prompt unavailable.", McpErrorCode.InvalidParams);

        return new GetPromptResult
        {
            Messages = [new PromptMessage
            {
                Role = Role.User,
                Content = new TextContentBlock
                {
                    Text = "Use search_evidence for the application and criteria I specify. " +
                        "Explain supported matches, related evidence and gaps separately. Preserve uncertainty " +
                        "and ask me about missing evidence. Use only the fields returned for this application."
                }
            }]
        };
    }
}
