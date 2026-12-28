using System.ComponentModel;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Proposals;

namespace TailorFolio.Mcp.Tools;

[McpServerToolType]
public sealed class TailoringTools
{
    internal const string Search = "search_evidence";
    internal const string Tailor = "tailor_resume";

    [McpServerTool(Name = Search, ReadOnly = true, UseStructuredContent = true)]
    [Description("Match reviewed criteria against evidence explicitly granted for one private application.")]
    public static async Task<SearchResult> SearchAsync(Guid application, SearchRequest request, IEvidenceSearch search,
        IHttpContextAccessor accessor, CancellationToken cancellationToken)
    {
        var caller = accessor.HttpContext?.Features.Get<Delegation>() ?? throw new McpException("NOT_FOUND");
        return await search.SearchAsync(caller, application, request, cancellationToken)
            ?? throw new McpException("NOT_FOUND");
    }

    public sealed record Suggestion(Guid ProposalId, int DraftVersion, ProposalState State, bool NeedsRefresh,
        string? Text, string? Reason);

    [McpServerTool(Name = Tailor, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true)]
    [Description("Save one private wording suggestion for an authorized draft field. Keep the same request ID when retrying.")]
    public static async Task<Suggestion> TailorAsync(Guid draft, RequestProposal request, ProposalWorkflow workflow,
        IHttpContextAccessor accessor, CancellationToken cancellationToken)
    {
        var caller = accessor.HttpContext?.Features.Get<Delegation>() ?? throw new McpException("NOT_FOUND");
        var result = await workflow.SubmitAsync(new(caller.Owner, caller), draft, request, cancellationToken);
        if (result.Proposal is not { } proposal) throw new McpException(result.Error ?? "NOT_FOUND");
        return new(proposal.Id, proposal.DraftVersion, proposal.State, proposal.NeedsRefresh,
            proposal.Text, proposal.Reason);
    }
}
