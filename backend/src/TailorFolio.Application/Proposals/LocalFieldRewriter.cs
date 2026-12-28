namespace TailorFolio.Application.Proposals;

/// <summary>Deterministic English resume wording. Only remove the first-person subject of a recognized action.</summary>
public sealed class LocalFieldRewriter : IFieldRewriter, IRewriteEvidence
{
    private const string Reason = "Removed the first-person subject and kept the recorded action and details.";
    private static readonly HashSet<string> Actions = new(StringComparer.Ordinal)
    {
        "analyzed", "built", "coordinated", "created", "designed", "developed", "implemented",
        "improved", "maintained", "managed", "mentored", "organized", "tested", "trained", "wrote"
    };

    public Task<RewriteResponse> RewriteAsync(RewriteRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var intent = request.Intent;
        var english = intent.Language.Equals("en", StringComparison.OrdinalIgnoreCase) ||
            intent.Language.StartsWith("en-", StringComparison.OrdinalIgnoreCase);
        var text = english && intent.Style.Equals("concise", StringComparison.OrdinalIgnoreCase)
            ? Rewrite(request.Source.Text)
            : null;
        if (text is null || (!intent.Focus.Equals("concision", StringComparison.OrdinalIgnoreCase) &&
                             !text.Contains(intent.Focus, StringComparison.OrdinalIgnoreCase)) ||
            text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length > intent.MaxWords)
            return Task.FromResult(new RewriteResponse(request.Target, RewriteOutcome.InsufficientSource, null,
                "There is no supported edit for this focus and length."));

        return Task.FromResult(new RewriteResponse(request.Target, RewriteOutcome.Proposed, text, Reason));
    }

    public bool Supports(RewriteSource source, RewriteResponse candidate) =>
        candidate.Reason == Reason && Rewrite(source.Text) is { } expected && candidate.Text == expected;

    private static string? Rewrite(string text)
    {
        var trimmed = text.Trim();
        if (!trimmed.StartsWith("I ", StringComparison.Ordinal)) return null;
        var tail = trimmed[2..];
        var end = tail.IndexOf(' ');
        if (end <= 0 || !Actions.Contains(tail[..end])) return null;
        return char.ToUpperInvariant(tail[0]) + tail[1..];
    }
}
