using System.ComponentModel;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Grants;

namespace TailorFolio.Mcp.Tools;

[McpServerToolType]
public sealed class DraftTools
{
    internal const string Create = "create_resume";
    internal const string Read = "get_resume";
    internal const string Recover = "get_operation";

    [McpServerTool(Name = Create, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true)]
    [Description("Create a private resume from granted master fields at the current application version. Reuse the request ID for retries.")]
    public static async Task<DraftOperation> CreateAsync(CreateDelegatedDraft request, IDelegatedDrafts drafts,
        IHttpContextAccessor accessor, CancellationToken cancellationToken)
    {
        if (request is null) throw new McpException("INVALID_DRAFT");
        var result = await drafts.CreateAsync(Current(accessor), request, cancellationToken);
        return result.Operation ?? throw new McpException(result.Error ?? "NOT_FOUND");
    }

    [McpServerTool(Name = Read, ReadOnly = true, UseStructuredContent = true)]
    [Description("Read the current draft version and its permitted bound fields.")]
    public static async Task<DelegatedDraft> ReadAsync(Guid draft, IDelegatedDrafts drafts,
        IHttpContextAccessor accessor, CancellationToken cancellationToken) =>
        await drafts.ReadAsync(Current(accessor), draft, cancellationToken) ?? throw new McpException("NOT_FOUND");

    [McpServerTool(Name = Recover, ReadOnly = true, UseStructuredContent = true)]
    [Description("Recover a private draft creation receipt under its original live grant.")]
    public static async Task<DraftOperation> RecoverAsync(Guid operation, IDelegatedDrafts drafts,
        IHttpContextAccessor accessor, CancellationToken cancellationToken) =>
        await drafts.RecoverAsync(Current(accessor), operation, cancellationToken) ?? throw new McpException("NOT_FOUND");

    private static Delegation Current(IHttpContextAccessor accessor) =>
        accessor.HttpContext?.Features.Get<Delegation>() ?? throw new McpException("NOT_FOUND");
}
