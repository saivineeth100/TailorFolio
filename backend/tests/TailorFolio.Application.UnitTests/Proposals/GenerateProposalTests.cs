using TailorFolio.Application.Proposals;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.Application.UnitTests.Proposals;

public sealed class GenerateProposalTests
{
    private const string Source = "Built deployment tooling and mentored developers.";
    private const string Candidate = "Built deployment tooling.";
    private static readonly RewriteIntent Intent = new("deployment tooling", "concise", 5, "en");
    private static readonly Guid Workspace = Guid.Parse("b6dc1d18-0dd3-4acd-9d7d-cf55dde8ed36");
    private static readonly ProposalCaller Caller = new(new("actor", Workspace, "web"));
    private static readonly DraftFieldId Target = new(new(new(Workspace.ToString(), "private-draft"), "private-item"), new("summary"));
    private static readonly FieldBinding Binding = new(Target, new(Workspace.ToString(), "private-record"), 4);
    private static readonly ProposalVersions Versions = new(7, 4, Guid.Empty, 2, 8);
    private static readonly ProposalField Current = new(Binding, Versions, Source, true);

    [Fact]
    public async Task SendsExactlyOneSourceUnderAnOpaqueHandle()
    {
        var fixture = new Fixture();
        var result = await fixture.RunAsync();

        Assert.Equal(new(GenerationStatus.Review, new(Binding, Versions, Candidate, "Matches the focus.")), result);
        var request = Assert.Single(fixture.Requests);
        Assert.Equal("rewrite_field", request.Task);
        Assert.Equal("summary", request.Field);
        Assert.Equal(new RewriteSource("summary", 4, Source), request.Source);
        Assert.True(Guid.TryParseExact(request.Target, "N", out _));
        Assert.Equal(Intent, request.Intent);
    }

    [Theory]
    [InlineData("access", GenerationStatus.Unavailable)]
    [InlineData("lock", GenerationStatus.ReviewRequired)]
    [InlineData("source", GenerationStatus.ReviewRequired)]
    public async Task IneligibleFieldsNeverReachTheProvider(string change, GenerationStatus status)
    {
        var fixture = new Fixture(Change(change));
        Assert.Equal(new(status), await fixture.RunAsync());
        Assert.Empty(fixture.Requests);
    }

    [Theory]
    [InlineData("access", GenerationStatus.Unavailable)]
    [InlineData("lock", GenerationStatus.ReviewRequired)]
    [InlineData("source", GenerationStatus.ReviewRequired)]
    [InlineData("binding", GenerationStatus.ReviewRequired)]
    [InlineData("draft", GenerationStatus.ReviewRequired)]
    [InlineData("job", GenerationStatus.ReviewRequired)]
    [InlineData("design", GenerationStatus.ReviewRequired)]
    public async Task DropsLateResultsWhenTheSnapshotChanges(string change, GenerationStatus status)
    {
        var fixture = new Fixture(Current, _ => Change(change));
        Assert.Equal(new(status), await fixture.RunAsync());
        Assert.Single(fixture.Requests);
    }

    [Theory]
    [InlineData("target", GenerationStatus.InvalidResponse)]
    [InlineData("unsupported", GenerationStatus.InvalidResponse)]
    [InlineData("markup", GenerationStatus.InvalidResponse)]
    [InlineData("length", GenerationStatus.InvalidResponse)]
    [InlineData("insufficient", GenerationStatus.InsufficientSource)]
    public async Task ValidatesProviderResponses(string change, GenerationStatus status)
    {
        var fixture = new Fixture
        {
            Reply = response => change switch
            {
                "target" => response with { Target = "private-item" },
                "unsupported" => response with { Text = "Led deployment engineering." },
                "markup" => response with { Reason = "<b>Markup</b>" },
                "length" => response with { Text = "One two three four five six" },
                _ => response with { Text = null, Outcome = RewriteOutcome.InsufficientSource }
            }
        };
        Assert.Equal(new(status), await fixture.RunAsync());
    }

    [Fact]
    public async Task CancelledProviderOutputNeverReachesReview()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var fixture = new Fixture(Current, field =>
        {
            cancellation.Cancel();
            return field;
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.RunAsync(cancellation.Token));
    }

    private static ProposalField? Change(string change) => change switch
    {
        "access" => null,
        "lock" => Current with { Eligible = false },
        "source" => Current with { Versions = Versions with { Source = 5 } },
        "binding" => Current with { Binding = new(Target, new(Workspace.ToString(), "other-record"), 4) },
        "draft" => Current with { Versions = Versions with { Draft = 8 } },
        "job" => Current with { Versions = Versions with { Job = 3 } },
        "design" => Current with { Versions = Versions with { Design = 9 } },
        _ => throw new ArgumentOutOfRangeException(nameof(change))
    };

    private sealed class Fixture(ProposalField? field, Func<ProposalField?, ProposalField?>? onDispatch = null)
        : IProposalFields, IFieldRewriter, IRewriteEvidence
    {
        private ProposalField? current = field;

        public Fixture() : this(Current) { }

        public List<RewriteRequest> Requests { get; } = [];
        public Func<RewriteResponse, RewriteResponse>? Reply { get; init; }

        public Task<GenerationResult> RunAsync(CancellationToken? token = null) =>
            new GenerateProposal(this, this, this).RunAsync(Caller, Target, Intent, token ?? TestContext.Current.CancellationToken);

        public Task<ProposalField?> ReadAsync(ProposalCaller caller, DraftFieldId target, CancellationToken token)
        {
            Assert.Equal(Caller, caller);
            Assert.Equal(Target, target);
            token.ThrowIfCancellationRequested();
            return Task.FromResult(current);
        }

        public Task<RewriteResponse> RewriteAsync(RewriteRequest request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Requests.Add(request);
            if (onDispatch != null) current = onDispatch(current);
            var response = new RewriteResponse(request.Target, RewriteOutcome.Proposed, Candidate, "Matches the focus.");
            return Task.FromResult(Reply?.Invoke(response) ?? response);
        }

        public bool Supports(RewriteSource source, RewriteResponse candidate) =>
            source.Text == Source && candidate.Text == Candidate && candidate.Reason == "Matches the focus.";
    }
}
