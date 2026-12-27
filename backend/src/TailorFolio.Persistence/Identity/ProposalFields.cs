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

        var key = target.Key.Value;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        // Every read takes the owner lock, but the transaction ends before provider work starts.
        var delegation = caller.Delegation;
        ClientGrant? live = null;
        if (delegation is null)
        {
            if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        }
        else
        {
            if (delegation.Owner != owner || !delegation.Scopes.Contains("proposals.create")) return null;
            live = await LiveAsync(delegation, token);
            if (live is null) return null;
        }

        var workspace = owner.Workspace;
        var draft = await db.Set<DraftRow>().AsNoTracking().Where(d => d.WorkspaceId == workspace && d.Id == draftId)
            .Select(d => new { d.Application, d.Version, d.DesignVersion, d.Excluded }).SingleOrDefaultAsync(token);
        if (draft?.Application is not Guid application) return null;
        if (delegation is not null && live is not null)
        {
            // The item is part of consent because a draft can bind the same key more than once.
            var permission = new Permission("tailor_resume", draftId, ProposalTarget.ConsentField(itemId, key),
                Application: application);
            if (!new Access(Describe(live).Consent.Permissions, delegation.Scopes).Allows(new(permission))) return null;
        }

        var field = await db.Set<DraftFieldRow>().AsNoTracking().Where(f => f.WorkspaceId == workspace &&
                f.DraftId == draftId && f.Item == itemId && f.Key == key)
            .Select(f => new { f.SourceRecord, f.SourceVersion, f.Locked, f.Hidden }).SingleOrDefaultAsync(token);
        if (field is null || field.SourceRecord is not Guid source || field.SourceVersion is not int acceptedVersion)
            return null;

        var job = await db.Set<JobVersion>().Where(j => j.WorkspaceId == workspace && j.Id == application)
            .OrderByDescending(j => j.Version).Select(j => new { j.Version, j.ExcludedRecords }).FirstOrDefaultAsync(token);
        if (job is null) return null;

        var permitted = Eligible(workspace).Where(f => f.Record.Id == source && f.Field.Key == key);
        var metadata = await permitted.Select(f => new { f.Record.Kind, f.Field.Version, f.Field.Descriptive })
            .SingleOrDefaultAsync(token);
        if (metadata is null) return null;

        var versions = new ProposalVersions(draft.Version, metadata.Version, application, job.Version, draft.DesignVersion ?? 0);
        var binding = new FieldBinding(target, new(workspace.ToString(), source.ToString()), acceptedVersion);
        var eligible = !field.Locked && !field.Hidden && metadata.Version == acceptedVersion &&
            !draft.Excluded.Contains(source) && !job.ExcludedRecords.Contains(source) &&
            ProfileRules.AllowsDraftWording(metadata.Kind, key, metadata.Descriptive);
        var text = eligible
            ? await permitted.Select(f => f.Field.Value).SingleAsync(token)
            : string.Empty;
        var now = clock.GetUtcNow();
        return delegation is not null && (delegation.Expires <= now || live!.Expires <= now)
            ? null
            : new(binding, versions, text, eligible);
    }
}
