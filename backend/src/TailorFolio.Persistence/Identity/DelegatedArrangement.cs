using TailorFolio.Application.Drafts;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Proposals;
using TailorFolio.Persistence.Designs;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Identity;

public sealed partial class GrantStore
{
    private const string ReadDesignAction = "get_resume_design";
    private const string ValidateResumeAction = "validate_resume";

    public async Task<DraftOperationResult> ForkAsync(Delegation caller, Guid parent, ForkDraft request,
        CancellationToken token)
    {
        if (!DraftStore.ValidFork(parent, request)) return new(null, "INVALID_DRAFT");
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var live = await LiveAsync(caller, token);
        if (live is null) return new(null, "NOT_FOUND");

        var permissions = Describe(live).Consent.Permissions;
        var access = new Access(permissions, caller.Scopes);
        if (!access.Allows(new(new(ForkResumeAction, parent)))) return new(null, "NOT_FOUND");
        var source = await FindDraftAsync(caller, parent, token);
        if (source is null || !await CanReadAsync(caller, access, source, token) ||
            await CompleteFieldsAsync(caller, access, permissions, source, token) is null)
            return new(null, "NOT_FOUND");

        if (source.DesignVersion.HasValue)
        {
            if (!access.Allows(new(Permission.Catalog)) ||
                !await AllowsDraftActionAsync(caller, access, source, ReadDesignAction, token))
                return new(null, "NOT_FOUND");
            var (design, issue) = await drafts.InspectArrangementAsync(caller.Owner, parent, token);
            if (design is null) return new(null, issue ?? "INVALID_DESIGN");
            if (await UsesArchivedComponentAsync(caller, design, token)) return new(null, "COMPONENT_ARCHIVED");
        }

        var fingerprint = OperationReceipt.FingerprintFor(new { parent, request });
        return await WriteDraftOperationAsync(caller, live, ForkResumeAction, request.RequestId, fingerprint,
            ct => drafts.StageForkAsync(caller.Owner, parent, Guid.NewGuid(), request, fingerprint, ct), tx, token);
    }

    public async Task<DraftOperationResult> ArrangeAsync(Delegation caller, Guid draft, ArrangeDelegatedDraft request,
        CancellationToken token)
    {
        if (draft == Guid.Empty || request.RequestId == Guid.Empty || request.ExpectedVersion is <= 0 or int.MaxValue ||
            (request.ItemOrder is null && request.Component is null) ||
            request.ItemOrder is { Length: > DraftStore.MaxFields } ||
            request.Component is { } component && (component.Item == Guid.Empty || component.Version <= 0 ||
                string.IsNullOrWhiteSpace(component.Component) || component.Component.Length > 100))
            return new(null, "INVALID_DRAFT");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        var live = await LiveAsync(caller, token);
        if (live is null) return new(null, "NOT_FOUND");
        var permissions = Describe(live).Consent.Permissions;
        var access = new Access(permissions, caller.Scopes);
        // Application-level grants must also satisfy the resolved draft's current role.
        if (!(await WorkspaceAccess.MapAsync(db, caller.Owner, token)).Allows(Capability.Edit, draft))
            return new(null, "NOT_FOUND");
        var snapshot = await FindDraftAsync(caller, draft, token);
        if (snapshot is null || !await CanReadAsync(caller, access, snapshot, token)) return new(null, "NOT_FOUND");
        var fields = await CompleteFieldsAsync(caller, access, permissions, snapshot, token);
        if (fields is not { Length: > 0 }) return new(null, "NOT_FOUND");

        var items = fields.Select(field => field.Item).Distinct().ToArray();
        if (request.ItemOrder is { } order &&
            (order.Length != items.Length || !order.ToHashSet().SetEquals(items)))
            return new(null, "INVALID_DRAFT");
        if (request.Component is { } placement && !items.Contains(placement.Item))
            return new(null, "NOT_FOUND");
        if ((request.Component is not null || snapshot.DesignVersion.HasValue) &&
            (!access.Allows(new(Permission.Catalog)) ||
                !await AllowsDraftActionAsync(caller, access, snapshot, ReadDesignAction, token)))
            return new(null, "NOT_FOUND");

        var appScope = snapshot.Application is Guid app &&
            access.Allows(new(new(EditResumeAction, app, "arrange", Application: app))) &&
            await OwnsDraftCreationAsync(caller, draft, token);
        var targets = fields.Where(field => request.ItemOrder is not null || field.Item == request.Component?.Item);
        if (!appScope && !targets.All(field => access.Allows(new(new(EditResumeAction, draft,
            ProposalTarget.ConsentField(field.Item, field.Key))))))
            return new(null, "NOT_FOUND");

        var locked = fields.Where(field => field.Locked).Select(field => field.Item).ToHashSet();
        if (request.Component is { } change && locked.Contains(change.Item) ||
            request.ItemOrder is { } requested && items.Where((item, index) => requested[index] != item).Any(locked.Contains))
            return new(null, "REVIEW_REQUIRED");

        var fingerprint = OperationReceipt.FingerprintFor(new { draft, request });
        return await WriteDraftOperationAsync(caller, live, EditResumeAction, request.RequestId, fingerprint,
            ct => drafts.StageArrangementAsync(caller.Owner, draft, request, locked, ct), tx, token);
    }

    public async Task<DelegatedDesign?> ReadDesignAsync(Delegation caller, Guid draft, CancellationToken token)
    {
        var result = await InspectDelegatedDesignAsync(caller, draft, ReadDesignAction, token);
        return result.Design;
    }

    public async Task<DelegatedValidation?> ValidateAsync(Delegation caller, Guid draft, CancellationToken token)
    {
        var result = await InspectDelegatedDesignAsync(caller, draft, ValidateResumeAction, token);
        return result.Reference is { } reference ? new(reference, result.Issue is null, result.Issue) : null;
    }

    private async Task<(DraftReference? Reference, DelegatedDesign? Design, string? Issue)> InspectDelegatedDesignAsync(
        Delegation caller, Guid draft, string action, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var live = await LiveAsync(caller, token);
        if (live is null) return default;
        var permissions = Describe(live).Consent.Permissions;
        var access = new Access(permissions, caller.Scopes);
        var snapshot = await FindDraftAsync(caller, draft, token);
        if (snapshot is null || !access.Allows(new(Permission.Catalog)) ||
            !await CanReadAsync(caller, access, snapshot, token) ||
            !await AllowsDraftActionAsync(caller, access, snapshot, action, token) ||
            await CompleteFieldsAsync(caller, access, permissions, snapshot, token) is null)
            return default;

        var result = await drafts.InspectArrangementAsync(caller.Owner, draft, token);
        return IsCurrent(caller, live) ? (new(draft, snapshot.Version), result.Design, result.Issue) : default;
    }

    private async Task<DelegatedDraftField[]?> CompleteFieldsAsync(Delegation caller, Access access,
        Permission[] permissions, DraftBoundary draft, CancellationToken token)
    {
        if (draft.Application is not Guid job) return null;
        var fields = await ReadDelegatedFieldsAsync(caller, access, permissions, draft, job, token, includeText: false);
        if (fields.Any(field => field.SourceChanged)) return null;
        var count = await db.Set<DraftFieldRow>().CountAsync(f => f.WorkspaceId == caller.Owner.Workspace &&
            f.DraftId == draft.Id, token);
        return count == fields.Length ? fields : null;
    }

    private Task<bool> UsesArchivedComponentAsync(Delegation caller, DelegatedDesign design, CancellationToken token)
    {
        var ids = design.Placements.Select(placement => Guid.TryParseExact(placement.Component, "D", out var id)
            ? id : Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0) return Task.FromResult(false);
        var versions = db.Set<CustomComponentRow>().Where(row => row.WorkspaceId == caller.Owner.Workspace &&
            ids.Contains(row.Id));
        return versions.AnyAsync(row => row.Archived &&
            !versions.Any(next => next.Id == row.Id && next.Version > row.Version), token);
    }
}
