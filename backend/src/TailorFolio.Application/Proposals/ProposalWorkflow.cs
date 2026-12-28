using TailorFolio.Application.Operations;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.Application.Proposals;

public sealed record RequestProposal(Guid RequestId, Guid Item, string Key, RewriteIntent Intent);
public enum ProposalState { Pending, Accepted, Rejected, Undone }

public sealed record ProposalReview(Guid Id, Guid Item, string Key, int DraftVersion, ProposalState State,
    bool NeedsRefresh, string? SourceText = null, string? PreviousText = null, string? Text = null, string? Reason = null)
{
    public override string ToString() => nameof(ProposalReview);
}

public sealed record ProposalResult(ProposalReview? Proposal, string? Error);
public sealed record DecideProposal(Guid RequestId, int ExpectedDraftVersion, string Action);
public sealed record ProposalDecision(int? DraftVersion, string? Error);

public interface IProposalStore
{
    /// <summary>A missing receipt lets generation proceed. An existing receipt is subject to current authorization.</summary>
    Task<ProposalResult?> RetryAsync(ProposalCaller caller, Guid draft, RequestProposal request, CancellationToken token);
    Task<ProposalResult> SaveAsync(ProposalCaller caller, Guid draft, RequestProposal request, GeneratedProposal candidate,
        CancellationToken token);
    Task<ProposalResult> ReviewAsync(Owner owner, Guid draft, Guid proposal, CancellationToken token);
    Task<ProposalDecision> DecideAsync(Owner owner, Guid draft, Guid proposal, DecideProposal request, CancellationToken token);
}

public sealed class ProposalWorkflow(GenerateProposal generate, IProposalStore store)
{
    public async Task<ProposalResult> SubmitAsync(ProposalCaller caller, Guid draft, RequestProposal request, CancellationToken token)
    {
        if (draft == Guid.Empty || request.RequestId == Guid.Empty || request.Item == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.Key) || request.Key.Length > 80 || request.Key.Contains('\0') ||
            !GenerateProposal.ValidIntent(request.Intent))
            return new(null, "INVALID_PROPOSAL");

        var prior = await store.RetryAsync(caller, draft, request, token);
        if (prior is not null) return prior;

        var target = new DraftFieldId(new(new(caller.Owner.Workspace.ToString(), draft.ToString()),
            request.Item.ToString()), new(request.Key));
        var result = await generate.RunAsync(caller, target, request.Intent, token);
        if (result.Proposal is { } candidate) return await store.SaveAsync(caller, draft, request, candidate, token);
        return new(null, result.Status switch
        {
            GenerationStatus.Unavailable => "NOT_FOUND",
            GenerationStatus.ReviewRequired => "REVIEW_REQUIRED",
            GenerationStatus.InsufficientSource => "INSUFFICIENT_SOURCE",
            GenerationStatus.InvalidRequest => "INVALID_PROPOSAL",
            GenerationStatus.ProviderTimeout => "PROVIDER_TIMEOUT",
            _ => "INVALID_PROVIDER_RESPONSE"
        });
    }
}
