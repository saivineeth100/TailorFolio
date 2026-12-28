using TailorFolio.Application.Proposals;

namespace TailorFolio.Application.UnitTests.Proposals;

public sealed class LocalFieldRewriterTests
{
    [Theory]
    [InlineData("I built deployment tooling for two teams.", "deployment tooling", 10, "en", "concise", "Built deployment tooling for two teams.")]
    [InlineData("I built deployment tooling only for one team.", "concision", 10, "en-GB", "concise", "Built deployment tooling only for one team.")]
    [InlineData("I did not build deployment tooling.", "deployment tooling", 10, "en", "concise", null)]
    [InlineData("I built deployment tooling for two teams.", "latency", 10, "en", "concise", null)]
    [InlineData("I built deployment tooling for two teams.", "concision", 3, "en", "concise", null)]
    [InlineData("I built deployment tooling for two teams.", "concision", 10, "fr", "concise", null)]
    [InlineData("I built deployment tooling for two teams.", "concision", 10, "en", "formal", null)]
    public async Task OnlyProposesTheSupportedEdit(string source, string focus, int maxWords, string language, string style,
        string? expected)
    {
        var provider = new LocalFieldRewriter();
        var request = new RewriteRequest("target", "summary", new("summary", 1, source), new(focus, style, maxWords, language));
        var result = await provider.RewriteAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(expected, result.Text);
        Assert.Equal(expected is null ? RewriteOutcome.InsufficientSource : RewriteOutcome.Proposed, result.Outcome);
        Assert.Equal(expected is not null, provider.Supports(request.Source, result));
        Assert.False(provider.Supports(request.Source, result with { Text = "Led the entire deployment rollout." }));
    }
}
