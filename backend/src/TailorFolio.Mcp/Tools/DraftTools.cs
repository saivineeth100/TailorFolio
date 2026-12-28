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
    internal const string Fork = "fork_resume";
    internal const string Arrange = "edit_resume";
    internal const string ReadDesign = "get_resume_design";
    internal const string Validate = "validate_resume";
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
    [Description("Recover a private draft operation receipt under its original live grant.")]
    public static async Task<DraftOperation> RecoverAsync(Guid operation, IDelegatedDrafts drafts,
        IHttpContextAccessor accessor, CancellationToken cancellationToken) =>
        await drafts.RecoverAsync(Current(accessor), operation, cancellationToken) ?? throw new McpException("NOT_FOUND");

    [McpServerTool(Name = Fork, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true)]
    [Description("Fork an authorized private draft and preserve its accepted bindings, locks and eligible design.")]
    public static async Task<DraftOperation> ForkAsync(Guid parent, ForkDraft request, IDelegatedDrafts drafts,
        IHttpContextAccessor accessor, CancellationToken cancellationToken)
    {
        if (request is null) throw new McpException("INVALID_DRAFT");
        var result = await drafts.ForkAsync(Current(accessor), parent, request, cancellationToken);
        return result.Operation ?? throw new McpException(result.Error ?? "NOT_FOUND");
    }

    [McpServerTool(Name = Arrange, ReadOnly = false, Destructive = false, Idempotent = true, UseStructuredContent = true)]
    [Description("Arrange authorized unlocked draft items or replace a placement with an exact catalog component version.")]
    public static async Task<DraftOperation> ArrangeAsync(Guid draft, ArrangeDelegatedDraft request, IDelegatedDrafts drafts,
        IHttpContextAccessor accessor, CancellationToken cancellationToken)
    {
        if (request is null) throw new McpException("INVALID_DRAFT");
        var result = await drafts.ArrangeAsync(Current(accessor), draft, request, cancellationToken);
        return result.Operation ?? throw new McpException(result.Error ?? "NOT_FOUND");
    }

    [McpServerTool(Name = ReadDesign, ReadOnly = true, UseStructuredContent = true)]
    [Description("Read authorized placement handles and their exact component versions.")]
    public static async Task<DelegatedDesign> ReadDesignAsync(Guid draft, IDelegatedDrafts drafts,
        IHttpContextAccessor accessor, CancellationToken cancellationToken) =>
        await drafts.ReadDesignAsync(Current(accessor), draft, cancellationToken) ?? throw new McpException("NOT_FOUND");

    [McpServerTool(Name = Validate, ReadOnly = true, UseStructuredContent = true)]
    [Description("Check the current authorized draft design for compatible placements.")]
    public static async Task<DelegatedValidation> ValidateAsync(Guid draft, IDelegatedDrafts drafts,
        IHttpContextAccessor accessor, CancellationToken cancellationToken) =>
        await drafts.ValidateAsync(Current(accessor), draft, cancellationToken) ?? throw new McpException("NOT_FOUND");

    private static Delegation Current(IHttpContextAccessor accessor) =>
        accessor.HttpContext?.Features.Get<Delegation>() ?? throw new McpException("NOT_FOUND");
}
