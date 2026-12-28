using System.Security.Cryptography;
using System.Text.Json;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Proposals;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence.Identity;

public sealed partial class GrantStore : IProposalStore
{
    private const string DecisionOperation = "decide-proposal";

    private sealed record RecordedProposal(Guid Id, Guid DraftId, Guid Item, string Key, Guid Source, ProposalVersions Versions,
        Guid? GrantId, int? GrantVersion, string Client, string Fingerprint, ProposalState State, int? AppliedVersion);

    private IQueryable<ProposalRow> Proposals(Owner owner) => db.Set<ProposalRow>().AsNoTracking()
        .Where(p => p.WorkspaceId == owner.Workspace && p.Actor == owner.Actor);

    private static Task<RecordedProposal?> HeaderAsync(IQueryable<ProposalRow> rows, CancellationToken token) =>
        rows.Select(p => new RecordedProposal(p.Id, p.DraftId, p.Item, p.Key, p.SourceRecord,
            new ProposalVersions(p.DraftVersion, p.SourceVersion, p.Application, p.JobVersion, p.DesignVersion)
            {
                Policy = p.PolicyVersion
            },
            p.GrantId, p.GrantVersion, p.Client, p.Fingerprint, p.State, p.AppliedVersion)).SingleOrDefaultAsync(token);

    private static string ProposalFingerprint<T>(T request) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));

    public async Task<ProposalResult?> RetryAsync(ProposalCaller caller, Guid draft, RequestProposal request, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var access = await AuthorizeProposalCallerAsync(caller, token);
        return access is null ? new(null, "NOT_FOUND") : await ReplayAsync(caller, access, draft, request, token);
    }

    private async Task<ProposalResult?> ReplayAsync(ProposalCaller caller, ProposalAccess access, Guid draft,
        RequestProposal request, CancellationToken token)
    {
        var rows = Proposals(caller.Owner).Where(p => p.Client == caller.Owner.Client && p.RequestId == request.RequestId);
        var prior = await HeaderAsync(rows, token);
        if (prior is null) return null;
        if (prior.GrantId != caller.Delegation?.Grant || prior.GrantVersion != caller.Delegation?.Version)
            return new(null, "NOT_FOUND");

        var field = await ReadProposalFieldAsync(access, prior.DraftId, prior.Item, prior.Key, token);
        if (field is null || (caller.Delegation is not null && !field.Eligible)) return new(null, "NOT_FOUND");
        return prior.Fingerprint == ProposalFingerprint(new { draft, request })
            ? await ViewAsync(prior, field, rows, access, token)
            : new(null, "KEY_REUSED");
    }

    public async Task<ProposalResult> SaveAsync(ProposalCaller caller, Guid draft, RequestProposal request,
        GeneratedProposal candidate, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var access = await AuthorizeProposalCallerAsync(caller, token);
        if (access is null) return new(null, "NOT_FOUND");
        var prior = await ReplayAsync(caller, access, draft, request, token);
        if (prior is not null) return prior;

        var field = await ReadProposalFieldAsync(access, draft, request.Item, request.Key, token);
        if (field is null) return new(null, "NOT_FOUND");
        if (!field.Eligible || field.Binding != candidate.Binding || field.Versions != candidate.Versions)
            return new(null, "REVIEW_REQUIRED");

        var owner = caller.Owner;
        var versions = candidate.Versions;
        var row = new ProposalRow(owner.Workspace, Guid.NewGuid(), draft, request.Item, request.Key,
            Guid.Parse(candidate.Binding.Source.Field.Record.Value), versions.Source, versions.Draft, versions.Application,
            versions.Job, versions.Design, versions.Policy, owner.Actor, owner.Client, caller.Delegation?.Grant,
            caller.Delegation?.Version, request.RequestId, ProposalFingerprint(new { draft, request }),
            candidate.Text, candidate.Reason);
        db.Add(row);
        await db.SaveChangesAsync(token);
        if (access.Expires <= clock.GetUtcNow()) return new(null, "NOT_FOUND");
        await tx.CommitAsync(token);
        var view = new ProposalReview(row.Id, row.Item, row.Key, versions.Draft, row.State, false);
        return new(WithText(view, field, access, row.Text, row.Reason), null);
    }

    public async Task<ProposalResult> ReviewAsync(Owner owner, Guid draft, Guid proposal, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");
        var rows = Proposals(owner).Where(p => p.DraftId == draft && p.Id == proposal);
        var header = await HeaderAsync(rows, token);
        if (header is null) return new(null, "NOT_FOUND");
        var access = await AuthorizeOriginAsync(owner, header, token);
        var field = access is null ? null : await ReadProposalFieldAsync(access, draft, header.Item, header.Key, token);
        return await ViewAsync(header, field, rows, access, token);
    }

    // The owner can see the state of their proposal after revocation, but cannot recover its provider text.
    private async Task<ProposalAccess?> AuthorizeOriginAsync(Owner owner, RecordedProposal header, CancellationToken token)
    {
        if (header.GrantId is not Guid grant) return new(owner);
        if (!server.Enabled) return null;
        var live = await Rows(owner).SingleOrDefaultAsync(g => g.Id == grant && g.Version == header.GrantVersion &&
            g.Client == header.Client && g.Issuer == server.Issuer && g.Revoked == null, token);
        return live is null || live.Expires <= clock.GetUtcNow() ? null :
            new(owner, new Access(Describe(live).Consent.Permissions, ["proposals.create"]), live.Expires);
    }

    private static bool SameSource(RecordedProposal header, ProposalField? field) =>
        field is { Eligible: true } && field.Binding.Source.Field.Record.Value == header.Source.ToString() &&
        field.Binding.Source.Version == header.Versions.Source;

    private static bool Current(RecordedProposal header, ProposalField? field) =>
        field is { Eligible: true } && SameSource(header, field) && field.Versions == header.Versions;

    private async Task<ProposalResult> ViewAsync(RecordedProposal header, ProposalField? field,
        IQueryable<ProposalRow> rows, ProposalAccess? access, CancellationToken token)
    {
        // A draft edit may follow an owner decision. Only a current pending candidate carries review text.
        var current = header.State == ProposalState.Pending && Current(header, field);
        var view = new ProposalReview(header.Id, header.Item, header.Key, field?.Versions.Draft ?? header.Versions.Draft,
            header.State, header.State == ProposalState.Pending && !current);
        if (!current || field is null || access is null) return new(view, null);

        var content = await rows.Select(p => new { p.Text, p.Reason }).SingleAsync(token);
        return access.Expires <= clock.GetUtcNow()
            ? new(view with { NeedsRefresh = true }, null)
            : new(WithText(view, field, access, content.Text, content.Reason), null);
    }

    private static ProposalReview WithText(ProposalReview view, ProposalField field, ProposalAccess access,
        string text, string reason) => access.Owner.Client == "web"
        ? view with { SourceText = field.SourceText, PreviousText = field.Replacement ?? field.SourceText, Text = text, Reason = reason }
        : view with { Text = text, Reason = reason };

    public async Task<ProposalDecision> DecideAsync(Owner owner, Guid draft, Guid proposal, DecideProposal request,
        CancellationToken token)
    {
        if (request.RequestId == Guid.Empty || request.ExpectedDraftVersion is <= 0 or int.MaxValue ||
            request.Action is not ("accept" or "reject" or "undo"))
            return new(null, "INVALID_PROPOSAL");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");
        var rows = Proposals(owner).Where(p => p.DraftId == draft && p.Id == proposal);
        var header = await HeaderAsync(rows, token);
        if (header is null) return new(null, "NOT_FOUND");

        var fingerprint = ProposalFingerprint(new { draft, proposal, request });
        var prior = await db.Receipts.AsNoTracking().SingleOrDefaultAsync(r => r.WorkspaceId == owner.Workspace &&
            r.Actor == owner.Actor && r.Client == owner.Client && r.Operation == DecisionOperation && r.Key == request.RequestId, token);
        if (prior is not null) return prior.Fingerprint == fingerprint
            ? new(checked((int)prior.Version), null)
            : new(null, "KEY_REUSED");

        var drafts = db.Set<DraftRow>().Where(d => d.WorkspaceId == owner.Workspace && d.Id == draft);
        var version = await drafts.Select(d => d.Version).SingleAsync(token);
        if (version != request.ExpectedDraftVersion) return new(null, "VERSION_MISMATCH");

        var next = await DecideUnderLockAsync(owner, header, rows, request.Action, version, token);
        if (next.Error is not null) return next;
        var nextVersion = next.DraftVersion.GetValueOrDefault();
        if (nextVersion != version)
            await drafts.ExecuteUpdateAsync(set => set.SetProperty(d => d.Version, nextVersion), token);

        db.Receipts.Add(new(owner.Workspace, Guid.NewGuid(), owner.Actor, owner.Client, DecisionOperation,
            request.RequestId, fingerprint, nextVersion, clock.GetUtcNow()));
        await db.SaveChangesAsync(token);
        if (request.Action == "accept" && header.GrantId is not null &&
            await AuthorizeOriginAsync(owner, header, token) is null)
            return new(null, "REVIEW_REQUIRED");
        await tx.CommitAsync(token);
        return next;
    }

    private async Task<ProposalDecision> DecideUnderLockAsync(Owner owner, RecordedProposal header,
        IQueryable<ProposalRow> rows, string action, int version, CancellationToken token)
    {
        if (action == "reject" && header.State == ProposalState.Pending)
        {
            await rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.State, ProposalState.Rejected), token);
            return new(version, null);
        }
        if (action == "undo" && header.State == ProposalState.Rejected)
        {
            await rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.State, ProposalState.Pending), token);
            return new(version, null);
        }

        if (action == "accept" && header.State == ProposalState.Pending)
            return await ApplyProposalAsync(owner, header, rows, version, token);
        if (action == "undo" && header.State == ProposalState.Accepted)
            return await UndoProposalAsync(owner, header, rows, version, token);
        return new(null, "INVALID_DECISION");
    }

    private IQueryable<DraftFieldRow> ProposalTargetRows(Owner owner, RecordedProposal header) =>
        db.Set<DraftFieldRow>().Where(f => f.WorkspaceId == owner.Workspace && f.DraftId == header.DraftId &&
            f.Item == header.Item && f.Key == header.Key);

    private async Task<ProposalDecision> ApplyProposalAsync(Owner owner, RecordedProposal header,
        IQueryable<ProposalRow> rows, int version, CancellationToken token)
    {
        var access = await AuthorizeOriginAsync(owner, header, token);
        var field = access is null ? null : await ReadProposalFieldAsync(access, header.DraftId, header.Item, header.Key, token);
        if (field is null || !Current(header, field)) return new(null, "REVIEW_REQUIRED");

        var text = await rows.Select(p => p.Text).SingleAsync(token);
        await ProposalTargetRows(owner, header).ExecuteUpdateAsync(set => set.SetProperty(f => f.Replacement, text), token);
        var next = version + 1;
        await rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.State, ProposalState.Accepted)
            .SetProperty(p => p.AppliedVersion, next).SetProperty(p => p.PreviousReplacement, field.Replacement), token);
        return new(next, null);
    }

    private async Task<ProposalDecision> UndoProposalAsync(Owner owner, RecordedProposal header,
        IQueryable<ProposalRow> rows, int version, CancellationToken token)
    {
        if (version != header.AppliedVersion) return new(null, "REVIEW_REQUIRED");
        var field = await ReadProposalFieldAsync(new(owner), header.DraftId, header.Item, header.Key, token);
        if (!SameSource(header, field)) return new(null, "REVIEW_REQUIRED");

        var applied = await rows.Select(p => new { p.Text, p.PreviousReplacement }).SingleAsync(token);
        if (field?.Replacement != applied.Text) return new(null, "REVIEW_REQUIRED");
        await ProposalTargetRows(owner, header).ExecuteUpdateAsync(
            set => set.SetProperty(f => f.Replacement, applied.PreviousReplacement), token);
        await rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.State, ProposalState.Undone)
            .SetProperty(p => p.AppliedVersion, (int?)null).SetProperty(p => p.PreviousReplacement, (string?)null), token);
        return new(version + 1, null);
    }
}
