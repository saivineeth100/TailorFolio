using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Proposals;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Matching;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Identity;

public sealed partial class GrantStore : IProposalFields
{
    public async Task<ProposalField?> ReadAsync(ProposalCaller caller, DraftFieldId target, CancellationToken token)
    {
        var owner = caller.Owner;
        if (target.Item.Draft.Workspace != owner.Workspace.ToString() ||
            !Guid.TryParseExact(target.Item.Draft.Value, "D", out var draftId) ||
            !Guid.TryParseExact(target.Item.Value, "D", out var itemId)) return null;

        await using var tx = await db.Database.BeginTransactionAsync(token);
        var access = await AuthorizeProposalCallerAsync(caller, draftId, token);
        return access is null ? null : await ReadProposalFieldAsync(access, draftId, itemId, target.Key.Value, token);
    }

    private sealed record ProposalAccess(Owner Owner, Access? Consent = null, DateTimeOffset? Expires = null);

    // Hold the owner lock only while resolving or writing local state.
    private async Task<ProposalAccess?> AuthorizeProposalCallerAsync(ProposalCaller caller, Guid draft, CancellationToken token)
    {
        var owner = caller.Owner;
        if (caller.Delegation is not { } delegation)
            return await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, draft: draft) ? new(owner) : null;

        if (delegation.Owner != owner || !delegation.Scopes.Contains("proposals.create")) return null;
        var live = await LiveAsync(delegation, token);
        return live is null ? null : new(owner, new Access(Describe(live).Consent.Permissions, delegation.Scopes),
            live.Expires < delegation.Expires ? live.Expires : delegation.Expires);
    }

    private async Task<ProposalField?> ReadProposalFieldAsync(ProposalAccess access, Guid draftId, Guid itemId,
        string key, CancellationToken token)
    {
        var workspace = access.Owner.Workspace;
        var draft = await db.Set<DraftRow>().AsNoTracking().Where(d => d.WorkspaceId == workspace && d.Id == draftId)
            .Select(d => new { d.Application, d.Version, d.DesignVersion, d.Excluded }).SingleOrDefaultAsync(token);
        if (draft?.Application is not Guid application) return null;
        if (access.Consent is { } consent)
        {
            // The item is part of consent because a draft can bind the same key more than once.
            var permission = new Permission("tailor_resume", draftId, ProposalTarget.ConsentField(itemId, key),
                Application: application);
            if (!consent.Allows(new(permission))) return null;
        }

        var targetRows = db.Set<DraftFieldRow>().AsNoTracking().Where(f => f.WorkspaceId == workspace &&
            f.DraftId == draftId && f.Item == itemId && f.Key == key);
        var field = await targetRows.Select(f => new { f.SourceRecord, f.SourceVersion, f.Locked, f.Hidden })
            .SingleOrDefaultAsync(token);
        if (field is null || field.SourceRecord is not Guid source || field.SourceVersion is not int acceptedVersion)
            return null;

        var job = await db.Set<JobVersion>().Where(j => j.WorkspaceId == workspace && j.Id == application)
            .OrderByDescending(j => j.Version).Select(j => new { j.Version, j.ExcludedRecords }).FirstOrDefaultAsync(token);
        if (job is null) return null;

        var permitted = Eligible(workspace).Where(f => f.Record.Id == source && f.Field.Key == key);
        var metadata = await permitted.Select(f => new { f.Record.Kind, f.Field.Version, f.Field.Descriptive })
            .SingleOrDefaultAsync(token);
        if (metadata is null) return null;

        var policy = await db.Workspaces.Where(w => w.Id == workspace).Select(w => w.PolicyVersion).SingleAsync(token);
        var versions = new ProposalVersions(draft.Version, metadata.Version, application, job.Version, draft.DesignVersion ?? 0)
        {
            Policy = policy
        };
        var target = new DraftFieldId(new(new(workspace.ToString(), draftId.ToString()), itemId.ToString()), new(key));
        var binding = new FieldBinding(target, new(workspace.ToString(), source.ToString()), acceptedVersion);
        var eligible = !field.Locked && !field.Hidden && metadata.Version == acceptedVersion &&
            !draft.Excluded.Contains(source) && !job.ExcludedRecords.Contains(source) &&
            ProfileRules.AllowsDraftWording(metadata.Kind, key, metadata.Descriptive);
        var text = eligible
            ? await permitted.Select(f => f.Field.Value).SingleAsync(token)
            : string.Empty;
        var replacement = eligible && access.Owner.Client == "web"
            ? await targetRows.Select(f => f.Replacement).SingleAsync(token)
            : null;
        return access.Expires <= clock.GetUtcNow() ? null :
            new(binding, versions, text, eligible) { Replacement = replacement };
    }
}
