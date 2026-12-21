using System.Text.Json.Nodes;
using Json.Schema;
using static TailorFolio.Contracts.UnitTests.Integrations.IntegrationExamples;

namespace TailorFolio.Contracts.UnitTests.Integrations;

public sealed class RewritePayloadTests
{
    private static readonly JsonSchema RequestSchema = JsonSchema.FromText(Read("rewrite-request-v1.schema.json"));
    private static readonly JsonSchema ResponseSchema = JsonSchema.FromText(Block("6.2", 2));
    private readonly JsonObject request = Example("6.2");
    private readonly JsonObject proposal = Example("6.2", 1);
    private readonly JsonObject fixture = Fixture();

    private bool ValidRequest()
    {
        var binding = fixture["rewrite"]!;
        var source = fixture["facts"]![binding["record"]!.GetValue<string>()];
        return RequestSchema.Accepts(request)
            && JsonNode.DeepEquals(request["target"], binding["target"])
            && JsonNode.DeepEquals(request["field"], source?["field"])
            && JsonNode.DeepEquals(request["source"], source)
            && !ContainsRestrictedText(request);
    }

    private bool ValidResponse(JsonObject response) =>
        ResponseSchema.Accepts(response)
        && JsonNode.DeepEquals(response["target"], request["target"])
        && !ContainsRestrictedText(response);

    [Fact]
    public void OneBoundSummaryAllowsAProposalOrAnExplicitRefusal()
    {
        Assert.True(ValidRequest());
        Assert.True(ValidResponse(proposal));
        var insufficient = fixture["rewrite"]!["insufficient"]!.AsObject();
        Assert.True(ValidResponse(insufficient));
        insufficient["text"] = "Unsupported claim";
        Assert.False(ResponseSchema.Accepts(insufficient));
    }

    [Fact]
    public void RejectsExtraContextMultipleSourcesAndUnboundedIntent()
    {
        request["job"] = fixture["jobs"]!["J1"]!["text"]!.DeepClone();
        Assert.False(RequestSchema.Accepts(request));
        request.Remove("job");
        request["intent"]!["maxWords"] = 0;
        Assert.False(RequestSchema.Accepts(request));
        request["intent"]!["maxWords"] = 14;
        request["source"] = new JsonArray(request["source"]!.DeepClone(), fixture["facts"]!["A1"]!.DeepClone());
        Assert.False(RequestSchema.Accepts(request));
    }

    [Theory]
    [InlineData("version", "5")]
    [InlineData("field", "\"overview\"")]
    [InlineData("text", "\"An unrelated fact\"")]
    public void WellFormedSubstitutionsCannotReplaceTheBoundSource(string key, string json)
    {
        request["source"]![key] = JsonNode.Parse(json);
        Assert.True(RequestSchema.Accepts(request));
        Assert.False(ValidRequest());
    }

    [Theory]
    [InlineData("approved")]
    [InlineData("source")]
    [InlineData("locked")]
    public void ProviderCannotGrantItselfAuthority(string property)
    {
        proposal[property] = true;
        Assert.False(ResponseSchema.Accepts(proposal));
    }

    [Fact]
    public void EnforcesProposalTextAndReasonBounds()
    {
        proposal.Remove("text");
        Assert.False(ResponseSchema.Accepts(proposal));
        proposal["text"] = new string('x', 5001);
        Assert.False(ResponseSchema.Accepts(proposal));
        proposal["text"] = "Short";
        proposal["reason"] = new string('x', 501);
        Assert.False(ResponseSchema.Accepts(proposal));
    }

    [Fact]
    public void RefusesRedirectsAndRestrictedTextEvenWithAValidShape()
    {
        proposal["target"] = "B-summary-F2";
        Assert.True(ResponseSchema.Accepts(proposal));
        Assert.False(ValidResponse(proposal));
        proposal["target"] = request["target"]!.DeepClone();
        foreach (var item in fixture["restricted"]!.AsObject())
        {
            proposal["reason"] = item.Value!["text"]!.DeepClone();
            Assert.True(ResponseSchema.Accepts(proposal));
            Assert.False(ValidResponse(proposal));
            request["intent"]!["focus"] = item.Value!["text"]!.DeepClone();
            Assert.True(RequestSchema.Accepts(request));
            Assert.False(ValidRequest());
        }
    }
}
