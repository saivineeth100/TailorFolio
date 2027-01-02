using TailorFolio.Application.Operations;

namespace TailorFolio.Application.Grants;

/// <summary>Exact owner consent. Reviewed actions also bind the operation key and the
/// server-computed digest of the full versioned intent, including delivery options.</summary>
public sealed record Permission(string Action, Guid? Resource = null, string? Field = null,
    Guid? Operation = null, string? Digest = null, Guid? Application = null)
{
    public static readonly Permission Catalog = new("list_components");

    internal string? Scope => ScopeFor(Action);

    public static string? ScopeFor(string action) => action switch
    {
        "list_components" or "list_templates" or "list_themes" => "catalog.read",
        "create_application" => "applications.create",
        "get_application" => "applications.read",
        "search_evidence" => "evidence.search",
        "create_resume" or "fork_resume" => "drafts.create",
        "get_resume" or "get_resume_design" or "validate_resume" => "drafts.read",
        "edit_resume" => "drafts.arrange",
        "tailor_resume" => "proposals.create",
        "get_operation" => "operations.read",
        "create_design" or "save_design_version" => "designs.write",
        "create_profile_record" or "update_profile_record" => "profile.write",
        "preview_context_change" or "apply_context_change" => "context.write",
        "save_revision" => "revisions.create",
        "publish_resume" => "shares.create",
        "export_pdf" => "exports.create",
        "revoke_share" => "shares.revoke",
        "disable_tracking" => "tracking.disable",
        "get_analytics" => "analytics.read",
        _ => null
    };

    public bool Reviewed => Action is "create_profile_record" or "update_profile_record" or
        "apply_context_change" or "save_revision" or "publish_resume" or "export_pdf";

    public bool Valid()
    {
        if (Scope is null || Resource == Guid.Empty || Application == Guid.Empty) return false;
        if (Scope == "catalog.read") return Resource is null && Field is null && Application is null &&
            Operation is null && Digest is null;
        if (Resource is null || Field is { Length: > 128 } || Field is "notes" or "evidence") return false;
        if (Action is "edit_resume" or "tailor_resume" or "search_evidence" or "update_profile_record"
            && string.IsNullOrWhiteSpace(Field)) return false;
        if (Action == "search_evidence" && Application is null) return false;
        return Reviewed ? Operation is not null && Operation != Guid.Empty && Digest is { Length: 64 } &&
            Digest.All(char.IsAsciiHexDigit) : Operation is null && Digest is null;
    }
}

/// <summary>Construct only from server-resolved targets and current object policy, never from transport flags.</summary>
public sealed record Command(Permission Permission, bool Locked = false, bool Eligible = true);

public sealed class Access(IEnumerable<Permission> permissions, IEnumerable<string> scopes)
{
    private readonly HashSet<Permission> approved = [.. permissions];
    private readonly HashSet<string> issued = new(scopes, StringComparer.Ordinal);

    public bool Allows(Command command) =>
        command is { Locked: false, Eligible: true, Permission: { } target } && target.Valid() &&
        approved.Contains(target) && issued.Contains(target.Scope!);

    public bool AllowsBatch(IReadOnlyList<Command> commands) => commands.Count > 0 && commands.All(Allows);
}

public sealed record Consent(Guid RequestId, string Client, DateTimeOffset Expires, Permission[] Permissions);
public sealed record Grant(Guid Id, int Version, Consent Consent, DateTimeOffset? Revoked);
public sealed record Delegation(Owner Owner, Guid Grant, int Version, DateTimeOffset Expires, string[] Scopes);

public sealed record ResourceServer(string Issuer, string Audience)
{
    public bool Enabled => Https(Issuer) && Https(Audience);

    private static bool Https(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0;
}

public interface IGrants
{
    Task<Grant?> ApproveAsync(Owner owner, Consent consent, CancellationToken token);
    /// <summary>Reuse an active catalog-only approval for this client without extending its expiry.</summary>
    Task<Grant?> ConnectCatalogAsync(Owner owner, string client, CancellationToken token);
    Task<IReadOnlyList<Grant>?> ListAsync(Owner owner, CancellationToken token);
    /// <summary>Only active grants for the configured issuer and client, latest expiry first.</summary>
    Task<IReadOnlyList<Grant>> ForClientAsync(Owner owner, string client, CancellationToken token);
    Task<bool> RevokeAsync(Owner owner, Guid id, CancellationToken token);
    /// <summary>Returns action names permitted by the current grant and token from the supplied server catalog.</summary>
    Task<IReadOnlyList<string>> DiscoverAsync(Delegation caller, IReadOnlySet<string> actions, CancellationToken token);
    Task<bool> AllowsAsync(Delegation caller, Command[] commands, CancellationToken token);
    Task<IReadOnlyList<Command>> FilterAsync(Delegation caller, Command[] commands, CancellationToken token);
    /// <summary>Run only local database work using the same scoped transaction. Resolve locks and versions under the owner lock.</summary>
    Task<bool> ExecuteAsync(Delegation caller, Command[] commands, Func<CancellationToken, Task> write, CancellationToken token);
}
