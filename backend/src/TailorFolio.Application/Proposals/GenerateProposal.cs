using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.Application.Proposals;

public sealed record RewriteIntent(string Focus, string Style, int MaxWords, string Language)
{
    public override string ToString() => nameof(RewriteIntent);
}

public static class ProposalTarget
{
    /// <summary>Formats the exact draft item and key for a tailor_resume grant.</summary>
    public static string ConsentField(Guid item, string key) => $"{item:D}/{key}";
}

public sealed record ProposalCaller(Owner Owner, Delegation? Delegation = null);

/// <summary>Changes to job-wide and fork preferences advance the Job and Draft versions respectively.</summary>
public sealed record ProposalVersions(int Draft, int Source, Guid Application, int Job, int Design)
{
    public int Policy { get; init; }
}

/// <summary>The binding names the accepted source version. Versions holds the current revisions.</summary>
public sealed record ProposalField(FieldBinding Binding, ProposalVersions Versions, string SourceText, bool Eligible)
{
    public string? Replacement { get; init; }

    public override string ToString() => nameof(ProposalField);
}

public interface IProposalFields
{
    /// <summary>Resolve current access before projecting text. Return null when access is denied.
    /// Eligibility includes visibility, locks, descriptive field policy and matching preferences.</summary>
    Task<ProposalField?> ReadAsync(ProposalCaller caller, DraftFieldId target, CancellationToken token);
}

public sealed record RewriteSource(string Field, int Version, string Text)
{
    public override string ToString() => nameof(RewriteSource);
}

public sealed record RewriteRequest(string Target, string Field, RewriteSource Source, RewriteIntent Intent)
{
    public string Task => "rewrite_field";

    public override string ToString() => nameof(RewriteRequest);
}

public enum RewriteOutcome { Proposed = 1, InsufficientSource }

public sealed record RewriteResponse(string Target, RewriteOutcome Outcome, string? Text, string Reason)
{
    public override string ToString() => nameof(RewriteResponse);
}

public interface IFieldRewriter
{
    Task<RewriteResponse> RewriteAsync(RewriteRequest request, CancellationToken token);
}

public interface IRewriteEvidence
{
    /// <summary>Checks that the proposed wording and rationale are supported by this field alone.</summary>
    bool Supports(RewriteSource source, RewriteResponse candidate);
}

public enum GenerationStatus { Review, Unavailable, ReviewRequired, InvalidRequest, InvalidResponse, InsufficientSource }

/// <summary>Recheck live authorization and versions before storing, reading or deciding this candidate.</summary>
public sealed record GeneratedProposal(FieldBinding Binding, ProposalVersions Versions, string Text, string Reason)
{
    public override string ToString() => nameof(GeneratedProposal);
}

public sealed record GenerationResult(GenerationStatus Status, GeneratedProposal? Proposal = null);

public sealed class GenerateProposal(IProposalFields fields, IFieldRewriter rewriter, IRewriteEvidence evidence)
{
    private const int MaxTextLength = 5000;
    private const int MaxReasonLength = 500;

    public async Task<GenerationResult> RunAsync(ProposalCaller caller, DraftFieldId target, RewriteIntent intent,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!ValidIntent(intent) || target.Item.Draft.Workspace != caller.Owner.Workspace.ToString() ||
            (caller.Delegation is { } delegation && delegation.Owner != caller.Owner))
            return new(GenerationStatus.InvalidRequest);

        var before = await fields.ReadAsync(caller, target, token);
        if (before is null || before.Binding.Target != target) return new(GenerationStatus.Unavailable);
        if (!before.Eligible || before.Binding.Source.Version != before.Versions.Source)
            return new(GenerationStatus.ReviewRequired);
        if (!Bounded(before.SourceText, MaxTextLength)) return new(GenerationStatus.InsufficientSource);

        var key = target.Key.Value;
        var source = new RewriteSource(key, before.Binding.Source.Version, before.SourceText);
        var request = new RewriteRequest(Guid.NewGuid().ToString("N"), key, source, intent);
        token.ThrowIfCancellationRequested();
        var response = await rewriter.RewriteAsync(request, token);
        token.ThrowIfCancellationRequested();

        // Discard late results when access or any part of the original snapshot changes.
        var after = await fields.ReadAsync(caller, target, token);
        token.ThrowIfCancellationRequested();
        if (after is null || after.Binding.Target != target) return new(GenerationStatus.Unavailable);
        if (after != before) return new(GenerationStatus.ReviewRequired);
        if (!Valid(request, response)) return new(GenerationStatus.InvalidResponse);
        if (response.Outcome == RewriteOutcome.InsufficientSource) return new(GenerationStatus.InsufficientSource);
        if (!evidence.Supports(source, response)) return new(GenerationStatus.InvalidResponse);

        return new(GenerationStatus.Review, new(before.Binding, before.Versions, response.Text!, response.Reason));
    }

    internal static bool ValidIntent(RewriteIntent? intent) => intent is { MaxWords: > 0 and <= MaxTextLength } &&
        PlainText(intent.Focus, MaxReasonLength) && PlainText(intent.Style, 100) && PlainText(intent.Language, 35);

    private static bool Valid(RewriteRequest request, RewriteResponse? response)
    {
        if (response is null || response.Target != request.Target || !PlainText(response.Reason, MaxReasonLength))
            return false;

        return response.Outcome switch
        {
            RewriteOutcome.Proposed when PlainText(response.Text, MaxTextLength) =>
                response.Text!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length <= request.Intent.MaxWords,
            RewriteOutcome.InsufficientSource => response.Text is null,
            _ => false
        };
    }

    private static bool PlainText(string? text, int max) => Bounded(text, max) &&
        !text!.Any(ch => ch is '<' or '>' || (char.IsControl(ch) && ch is not ('\r' or '\n' or '\t')));

    private static bool Bounded(string? text, int max) =>
        text is { Length: > 0 } && text.Length <= max && !string.IsNullOrWhiteSpace(text);
}
