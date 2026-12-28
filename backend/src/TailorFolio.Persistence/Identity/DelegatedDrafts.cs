using Microsoft.EntityFrameworkCore.Storage;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Grants;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Matching;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Identity;

public sealed partial class GrantStore : IDelegatedDrafts
{
    private const string CreateResumeAction = "create_resume";
    private const string ForkResumeAction = "fork_resume";
    private const string EditResumeAction = "edit_resume";
    private const string ReadResumeAction = "get_resume";
    private const string RecoverAction = "get_operation";

    public async Task<DraftOperationResult> CreateAsync(Delegation caller, CreateDelegatedDraft request,
        CancellationToken token)
    {
        if (request.Application == Guid.Empty || request.ExpectedApplicationVersion <= 0 ||
            request.Selections is not { Length: > 0 })
            return new(null, "INVALID_DRAFT");

        var create = new CreateDraft(request.RequestId, request.Title, request.Application, request.Selections, [])
        {
            ExpectedApplicationVersion = request.ExpectedApplicationVersion
        };
        if (!DraftStore.Valid(create)) return new(null, "INVALID_DRAFT");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        var live = await LiveAsync(caller, token);
        if (live is null) return new(null, "NOT_FOUND");
        var commands = request.Selections.SelectMany(selection => selection.Fields.Select(key =>
            new Command(new Permission("search_evidence", selection.Record, key, Application: request.Application))))
            .Prepend(new Command(new Permission(CreateResumeAction, request.Application))).ToArray();
        if ((await AllowedAsync(caller, live, commands, token)).Length != commands.Length)
            return new(null, "NOT_FOUND");

        var fingerprint = OperationReceipt.FingerprintFor(create);
        return await WriteDraftOperationAsync(caller, live, CreateResumeAction, request.RequestId, fingerprint,
            ct => drafts.StageCreateAsync(caller.Owner, Guid.NewGuid(), create, fingerprint, ct),
            tx, token);
    }

    private async Task<DraftOperationResult> WriteDraftOperationAsync(Delegation caller, ClientGrant live, string action,
        Guid key, string fingerprint, Func<CancellationToken, Task<DraftResult>> write, IDbContextTransaction tx,
        CancellationToken token)
    {
        var owner = caller.Owner;
        // The key remains unique for the client even after a grant is replaced.
        var previous = await ClientReceipts(caller).SingleOrDefaultAsync(r => r.Operation == action && r.Key == key, token);
        if (previous is not null)
        {
            if (!OwnsReceipt(caller, previous)) return new(null, "NOT_FOUND");
            if (previous.Fingerprint != fingerprint) return new(null, "KEY_REUSED");
            var recovered = await OperationAsync(caller, live, previous, token);
            return recovered is null ? new(null, "NOT_FOUND") : new(recovered, null);
        }

        var result = await write(token);
        if (result.Saved is not { } saved) return new(null, result.Error);
        var now = clock.GetUtcNow();
        var receipt = new OperationReceipt(owner.Workspace, Guid.NewGuid(), owner.Actor, owner.Client,
            action, key, fingerprint, saved.Version, now)
        {
            ResultId = saved.Id,
            GrantId = caller.Grant,
            GrantVersion = caller.Version
        };
        db.Receipts.Add(receipt);
        db.Audits.Add(new(owner.Workspace, receipt.Id, owner.Actor, action, saved.Version, now));
        await db.SaveChangesAsync(token);

        var view = await OperationAsync(caller, live, receipt, token);
        if (view is null) return new(null, "NOT_FOUND");
        await tx.CommitAsync(token);
        return new(view, null);
    }

    public async Task<DraftOperation?> RecoverAsync(Delegation caller, Guid operation, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var live = await LiveAsync(caller, token);
        if (live is null) return null;
        var receipt = await ClientReceipts(caller).SingleOrDefaultAsync(r => r.Id == operation, token);
        if (receipt?.ResultId is not Guid draft || !OwnsReceipt(caller, receipt)) return null;

        var snapshot = await FindDraftAsync(caller, draft, token);
        if (snapshot is null) return null;
        var access = new Access(Describe(live).Consent.Permissions, caller.Scopes);
        if (!access.Allows(new(new(RecoverAction, operation))) &&
            (snapshot.Application is not Guid job || !access.Allows(new(new(RecoverAction, job, Application: job)))))
            return null;

        return await ReceiptViewAsync(caller, live, access, receipt, snapshot, token);
    }

    public async Task<DelegatedDraft?> ReadAsync(Delegation caller, Guid draft, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var live = await LiveAsync(caller, token);
        if (live is null) return null;
        var permissions = Describe(live).Consent.Permissions;
        var access = new Access(permissions, caller.Scopes);
        var snapshot = await FindDraftAsync(caller, draft, token);
        if (snapshot is null || !await CanReadAsync(caller, access, snapshot, token)) return null;

        var fields = snapshot.Application is Guid application
            ? await ReadDelegatedFieldsAsync(caller, access, permissions, snapshot, application, token)
            : [];
        return IsCurrent(caller, live) ? new(new(draft, snapshot.Version), fields) : null;
    }

    private async Task<DelegatedDraftField[]> ReadDelegatedFieldsAsync(Delegation caller, Access access,
        Permission[] permissions, DraftBoundary draft, Guid application, CancellationToken token, bool includeText = true)
    {
        var keys = permissions.Where(p => p.Action == "search_evidence" && p.Application == application &&
                access.Allows(new(p))).Select(p => p.Resource + "/" + p.Field).ToArray();
        if (keys.Length == 0) return [];
        var workspace = caller.Owner.Workspace;
        var excluded = await db.Set<JobVersion>().Where(j => j.WorkspaceId == workspace && j.Id == application)
            .OrderByDescending(j => j.Version).Select(j => j.ExcludedRecords).FirstOrDefaultAsync(token);
        if (excluded is null) return [];

        var sources = Eligible(workspace).Where(f => keys.Contains(f.Record.Id.ToString() + "/" + f.Field.Key) &&
            !draft.Excluded.Contains(f.Record.Id) && !excluded.Contains(f.Record.Id));
        var selected = db.Set<DraftFieldRow>().AsNoTracking().Where(f => f.WorkspaceId == workspace &&
            f.DraftId == draft.Id && !f.Hidden && f.SourceVersion != null);
        // Join only currently granted sources. A corrected source requires owner review before exposing wording again.
        var fields = from row in selected
                     join source in sources on new { row.SourceRecord, row.Key }
                         equals new { SourceRecord = (Guid?)source.Record.Id, source.Field.Key }
                     orderby row.Position
                     select new DelegatedDraftField(row.Item, row.Key, source.Record.Id, row.SourceVersion!.Value,
                         row.Locked, row.SourceVersion != source.Field.Version,
                         includeText && row.SourceVersion == source.Field.Version ? source.Field.Value : null);
        return await fields.ToArrayAsync(token);
    }

    private IQueryable<OperationReceipt> ClientReceipts(Delegation caller) => db.Receipts.AsNoTracking()
        .Where(r => r.WorkspaceId == caller.Owner.Workspace && r.Actor == caller.Owner.Actor &&
            r.Client == caller.Owner.Client && (r.Operation == CreateResumeAction ||
                r.Operation == ForkResumeAction || r.Operation == EditResumeAction));

    private static bool OwnsReceipt(Delegation caller, OperationReceipt receipt) =>
        receipt.GrantId == caller.Grant && receipt.GrantVersion == caller.Version;

    private bool IsCurrent(Delegation caller, ClientGrant live)
    {
        var now = clock.GetUtcNow();
        return live.Expires > now && caller.Expires > now;
    }

    private sealed record DraftBoundary(Guid Id, int Version, Guid? Application, int? DesignVersion, Guid[] Excluded);

    private Task<DraftBoundary?> FindDraftAsync(Delegation caller, Guid id, CancellationToken token) =>
        db.Set<DraftRow>().AsNoTracking().Where(d => d.WorkspaceId == caller.Owner.Workspace && d.Id == id)
            .Select(d => new DraftBoundary(d.Id, d.Version, d.Application, d.DesignVersion, d.Excluded)).SingleOrDefaultAsync(token);

    private Task<bool> CanReadAsync(Delegation caller, Access access, DraftBoundary draft, CancellationToken token) =>
        AllowsDraftActionAsync(caller, access, draft, ReadResumeAction, token);

    private async Task<bool> AllowsDraftActionAsync(Delegation caller, Access access, DraftBoundary draft, string action,
        CancellationToken token)
    {
        if (access.Allows(new(new(action, draft.Id)))) return true;
        return draft.Application is Guid app && access.Allows(new(new(action, app, Application: app))) &&
            await OwnsDraftCreationAsync(caller, draft.Id, token);
    }

    private Task<bool> OwnsDraftCreationAsync(Delegation caller, Guid draft, CancellationToken token) =>
        ClientReceipts(caller).AnyAsync(r => r.ResultId == draft &&
            (r.Operation == CreateResumeAction || r.Operation == ForkResumeAction) &&
            r.GrantId == caller.Grant && r.GrantVersion == caller.Version, token);

    private async Task<DraftOperation?> OperationAsync(Delegation caller, ClientGrant live, OperationReceipt receipt,
        CancellationToken token)
    {
        var draft = receipt.ResultId is Guid id ? await FindDraftAsync(caller, id, token) : null;
        if (draft is null) return null;
        var access = new Access(Describe(live).Consent.Permissions, caller.Scopes);
        return await ReceiptViewAsync(caller, live, access, receipt, draft, token);
    }

    private async Task<DraftOperation?> ReceiptViewAsync(Delegation caller, ClientGrant live, Access access,
        OperationReceipt receipt, DraftBoundary draft, CancellationToken token)
    {
        var reference = await CanReadAsync(caller, access, draft, token)
            ? new DraftReference(draft.Id, checked((int)receipt.Version))
            : null;
        return IsCurrent(caller, live) ? new(receipt.Id, "completed", reference) : null;
    }
}
