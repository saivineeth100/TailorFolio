using System.Text.Json;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Matching;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Identity;

public sealed partial class GrantStore(AccountContext db, TimeProvider clock, ResourceServer server, DraftStore drafts) : IGrants
{
    private const int MaxPermissions = 500;
    private static readonly TimeSpan ReviewWindow = TimeSpan.FromMinutes(10);

    private IQueryable<ClientGrant> Rows(Owner owner) => db.Set<ClientGrant>().AsNoTracking()
        .Where(g => g.WorkspaceId == owner.Workspace && g.Actor == owner.Actor);

    private static Grant Describe(ClientGrant row) => new(row.Id, row.Version,
        new(row.Id, row.Client, row.Expires, JsonSerializer.Deserialize<Permission[]>(row.Permissions)!), row.Revoked);

    private IQueryable<ClientGrant> Active(Owner owner, string client)
    {
        var now = clock.GetUtcNow();
        return Rows(owner).Where(g => g.Issuer == server.Issuer && g.Client == client &&
            g.Revoked == null && g.Expires > now).OrderByDescending(g => g.Expires).ThenBy(g => g.Id);
    }

    public async Task<IReadOnlyList<Grant>> ForClientAsync(Owner owner, string client, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return [];
        return (await Active(owner, client).ToListAsync(token)).Select(Describe).ToArray();
    }

    public Task<Grant?> ConnectCatalogAsync(Owner owner, string client, CancellationToken token) =>
        ApproveAsync(owner, new(Guid.NewGuid(), client, clock.GetUtcNow().AddDays(30), [Permission.Catalog]),
            reuseCatalog: true, token);

    public Task<Grant?> ApproveAsync(Owner owner, Consent consent, CancellationToken token) =>
        ApproveAsync(owner, consent, reuseCatalog: false, token);

    private async Task<Grant?> ApproveAsync(Owner owner, Consent consent, bool reuseCatalog, CancellationToken token)
    {
        if (consent.RequestId == Guid.Empty || owner.Actor == AccountContext.SharedEditorId && owner.Workspace != Seeding.DemoUserSeed.Team || !server.Enabled ||
            string.IsNullOrWhiteSpace(consent.Client) || consent.Client == "web" || consent.Client.Length > 200 ||
            consent.Client.Any(char.IsControl) || consent.Permissions is not { Length: > 0 and <= MaxPermissions })
            return null;
        var permissions = consent.Permissions.ToArray();
        if (permissions.Any(p => p is null || !p.Valid()) || permissions.Distinct().Count() != permissions.Length)
            return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return null;
        var access = await WorkspaceAccess.MapAsync(db, owner, token);
        if (!permissions.All(p => CanDelegate(access, p))) return null;
        await db.SetScopeAsync("app.member_write", owner.Workspace.ToString(), token);
        if (reuseCatalog)
        {
            // Two authorization tabs can both have rendered before the first approval committed.
            // Recheck under the owner lock and never substitute a broader or revoked grant.
            var existing = await Active(owner, consent.Client).ToListAsync(token);
            var match = existing.Select(Describe).FirstOrDefault(g => g.Consent.Permissions.SequenceEqual(permissions));
            if (match != null) return match;
        }
        // The owner's operation key is also the grant ID. Never reactivate a revoked retry.
        var prior = await Rows(owner).SingleOrDefaultAsync(g => g.Id == consent.RequestId, token);
        var expires = consent.Expires.ToUniversalTime();
        expires = expires.AddTicks(-(expires.Ticks % TimeSpan.TicksPerMicrosecond));
        if (prior is not null)
        {
            var saved = Describe(prior);
            return prior.Issuer == server.Issuer && prior.Client == consent.Client && prior.Expires == expires &&
                saved.Consent.Permissions.SequenceEqual(permissions) ? saved : null;
        }
        var now = clock.GetUtcNow();
        if (expires <= now || permissions.Any(p => p.Reviewed) && consent.Expires > now + ReviewWindow)
            return null;
        var row = new ClientGrant(owner.Workspace, consent.RequestId, owner.Actor, consent.Client,
            server.Issuer, 1, expires, JsonSerializer.Serialize(permissions), null);
        db.Add(row);
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return Describe(row);
    }

    public async Task<IReadOnlyList<Grant>?> ListAsync(Owner owner, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return null;
        var rows = await Rows(owner).OrderBy(g => g.Client).ThenBy(g => g.Id).ToListAsync(token);
        return rows.Select(Describe).ToArray();
    }

    public async Task<bool> RevokeAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return false;
        await db.SetScopeAsync("app.member_write", owner.Workspace.ToString(), token);
        var rows = Rows(owner).Where(g => g.Id == id);
        var now = clock.GetUtcNow();
        var changed = await rows.Where(g => g.Revoked == null).ExecuteUpdateAsync(update => update
            .SetProperty(g => g.Revoked, now).SetProperty(g => g.Version, g => g.Version + 1), token);
        var found = changed == 1 || await rows.AnyAsync(token);
        await tx.CommitAsync(token);
        return found;
    }

    private static bool CanDelegate(AccessMap access, Permission permission) => permission.Action switch
    {
        "list_components" or "list_templates" or "list_themes" or "get_application" or "search_evidence" or
            "get_resume" or "get_resume_design" or "validate_resume" or "get_operation" => true,
        "edit_resume" or "tailor_resume" or "save_design_version" => access.Allows(Capability.Edit, permission.Resource),
        "save_revision" => access.Allows(Capability.Approve, permission.Resource),
        "publish_resume" or "export_pdf" or "revoke_share" or "disable_tracking" or "get_analytics" =>
            access.Allows(Capability.Share, permission.Resource),
        _ => access.Allows(Capability.Edit)
    };

    private async Task<ClientGrant?> LiveAsync(Delegation caller, CancellationToken token)
    {
        var owner = caller.Owner;
        if (owner.Client == "web" || !server.Enabled) return null;
        await db.SetOwnerAsync(owner.Actor, token);
        if (await OperationsStore.AuthorizeAsync(db, owner, clock, token) is null) return null;
        var row = await Rows(owner).SingleOrDefaultAsync(g => g.Id == caller.Grant && g.Client == owner.Client &&
            g.Issuer == server.Issuer && g.Version == caller.Version && g.Revoked == null, token);
        var now = clock.GetUtcNow();
        if (row == null || row.Expires <= now || caller.Expires <= now) return null;
        // Re-evaluate the live membership for discovery and direct calls, including
        // outstanding grants issued before a role change. Keep every resource constraint.
        var access = await WorkspaceAccess.MapAsync(db, owner, token);
        if (access.Rights.Length > 0 || access.Overrides.Count > 0)
            await db.SetScopeAsync("app.member_write", owner.Workspace.ToString(), token);
        var allowed = Describe(row).Consent.Permissions.Where(p => CanDelegate(access, p)).ToArray();
        return row with { Permissions = JsonSerializer.Serialize(allowed) };
    }

    private sealed class EligibleField
    {
        internal required ProfileRecord Record { get; init; }
        internal required FieldRow Field { get; init; }
    }

    private IQueryable<EligibleField> Eligible(Guid workspace)
    {
        var versions = db.Set<ProfileVersion>().Where(v => v.WorkspaceId == workspace);
        var latest = versions.Where(v => !versions.Any(n => n.Id == v.Id && n.Version > v.Version));
        var settings = db.Set<EvidenceVersion>().Where(e => e.WorkspaceId == workspace);
        return from r in db.Set<ProfileRecord>()
               join v in latest on new { r.WorkspaceId, r.Id } equals new { v.WorkspaceId, v.Id }
               join f in db.Set<FieldRow>() on new { v.WorkspaceId, v.Id, v.Version }
                   equals new { f.WorkspaceId, f.Id, f.Version }
               where !v.ManualOnly && !f.ManualOnly && f.Visibility == Visibility.Eligible
                   && !latest.Any(p => p.Id == r.ParentId && p.ManualOnly)
                   && !settings.Any(e => e.Record == r.Id && e.Excluded &&
                       !settings.Any(n => n.Record == e.Record && n.Version > e.Version))
               select new EligibleField { Record = r, Field = f };
    }

    private async Task<Command[]> AllowedAsync(Delegation caller, ClientGrant row, Command[] commands, CancellationToken token)
    {
        var permissions = Describe(row).Consent.Permissions;
        var access = new Access(permissions, caller.Scopes);
        var candidates = commands.Where(access.Allows).ToArray();
        var searches = candidates.Where(c => c.Permission.Action == "search_evidence").Select(c => c.Permission).ToArray();
        if (searches.Length == 0) return candidates;

        // Resolve the latest versions before testing visibility. Do not project field values.
        var workspace = row.WorkspaceId;
        var ids = searches.Select(p => p.Resource!.Value).ToArray();
        var jobs = searches.Select(p => p.Application!.Value).ToArray();
        var fields = await Eligible(workspace).Where(x => ids.Contains(x.Record.Id))
            .Select(x => new { x.Record.Id, x.Field.Key }).ToListAsync(token);
        var eligible = fields.Select(f => (f.Id, f.Key)).ToHashSet();
        // A matching metadata permission requires a live field on the same record and application.
        var searchable = permissions.Where(p => p.Action == "search_evidence" &&
            eligible.Contains((p.Resource!.Value, p.Field!))).Select(p => (p.Application, p.Resource)).ToHashSet();
        var applications = db.Set<JobVersion>().Where(j => j.WorkspaceId == workspace);
        var exclusions = await applications.Where(j => jobs.Contains(j.Id) &&
            !applications.Any(n => n.Id == j.Id && n.Version > j.Version))
            .ToDictionaryAsync(j => j.Id, j => j.ExcludedRecords, token);
        bool Visible(Permission p) => p.Action != "search_evidence" ||
            (p.Field is "tags" or "setting" ? searchable.Contains((p.Application, p.Resource)) :
                eligible.Contains((p.Resource!.Value, p.Field!))) &&
            exclusions.TryGetValue(p.Application!.Value, out var blocked) && !blocked.Contains(p.Resource!.Value);
        return candidates.Where(c => Visible(c.Permission)).ToArray();
    }

    public async Task<IReadOnlyList<string>> DiscoverAsync(Delegation caller, IReadOnlySet<string> actions,
        CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var row = await LiveAsync(caller, token);
        if (row is null) return [];
        var candidates = Describe(row).Consent.Permissions.Where(p => actions.Contains(p.Action))
            .Select(p => new Command(p)).ToArray();
        var allowed = await AllowedAsync(caller, row, candidates, token);
        var now = clock.GetUtcNow();
        return caller.Expires > now && row.Expires > now
            ? allowed.Select(c => c.Permission.Action).Distinct(StringComparer.Ordinal).ToArray()
            : [];
    }

    public async Task<IReadOnlyList<Command>> FilterAsync(Delegation caller, Command[] commands, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var row = await LiveAsync(caller, token);
        if (row is null) return [];
        var allowed = await AllowedAsync(caller, row, commands, token);
        var now = clock.GetUtcNow();
        return caller.Expires > now && row.Expires > now ? allowed : [];
    }

    public async Task<bool> AllowsAsync(Delegation caller, Command[] commands, CancellationToken token) =>
        commands.Length > 0 && (await FilterAsync(caller, commands, token)).Count == commands.Length;

    public async Task<bool> ExecuteAsync(Delegation caller, Command[] commands, Func<CancellationToken, Task> write,
        CancellationToken token)
    {
        if (commands.Length == 0) return false;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var row = await LiveAsync(caller, token);
        if (row is null || (await AllowedAsync(caller, row, commands, token)).Length != commands.Length) return false;
        await write(token);
        if (await LiveAsync(caller, token) is null) return false;
        await tx.CommitAsync(token);
        return true;
    }
}
