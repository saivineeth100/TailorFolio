using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using static TailorFolio.Contracts.UnitTests.Integrations.IntegrationExamples;

namespace TailorFolio.Contracts.UnitTests.Integrations;

public sealed class McpEnvelopeTests
{
    private const string Revision = "2026-07-28";
    private const string Metadata = "io.modelcontextprotocol/";
    private static readonly JsonSchema Arguments = JsonSchema.FromText(Block("4.2"));
    private readonly JsonObject call = Example("3.3");
    private readonly JsonObject reply = Example("3.4");
    private readonly JsonObject selection = Example("5.3");
    private readonly Dictionary<string, string> headers = Block("3.3", language: "http")
        .Split('\n').Skip(1).Select(line => line.Split(':', 2))
        .ToDictionary(parts => parts[0], parts => parts[1].Trim(), StringComparer.OrdinalIgnoreCase);

    private static bool IsRequestId(JsonNode? node)
    {
        // Parsed numbers and programmatically constructed retry IDs can have different CLR types.
        var id = JsonSerializer.SerializeToElement(node);
        return id.ValueKind == JsonValueKind.String || (id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out _));
    }

    // This is the illustrated private create path, not a general JSON-RPC dispatcher.
    private bool ValidCall()
    {
        var parameters = call["params"];
        var meta = parameters?["_meta"];
        var arguments = parameters?["arguments"];
        return JsonNode.DeepEquals(call["jsonrpc"], "2.0")
            && IsRequestId(call["id"])
            && headers.GetValueOrDefault("MCP-Protocol-Version") == Revision
            && meta?[Metadata + "protocolVersion"]?.ToString() == Revision
            && meta?[Metadata + "clientInfo"]?["name"]?.GetValue<string>().Length > 0
            && meta?[Metadata + "clientInfo"]?["version"]?.GetValue<string>().Length > 0
            && meta?[Metadata + "clientCapabilities"] is JsonObject
            && headers.GetValueOrDefault("Mcp-Method") == "tools/call"
            && call["method"]?.ToString() == "tools/call"
            && headers.GetValueOrDefault("Mcp-Name") == "create_resume"
            && parameters?["name"]?.ToString() == "create_resume"
            && Arguments.Accepts(arguments)
            && JsonNode.DeepEquals(arguments?["applicationId"], selection["applicationId"])
            && JsonNode.DeepEquals(arguments?["selectionId"], selection["selectionId"])
            && !ContainsRestrictedText(call);
    }

    private bool ValidReply()
    {
        var result = reply["result"];
        var draft = result?["structuredContent"];
        return JsonNode.DeepEquals(reply["jsonrpc"], "2.0") && !reply.ContainsKey("error")
            && JsonNode.DeepEquals(reply["id"], call["id"])
            && JsonNode.DeepEquals(result?["isError"], false)
            && result?["content"] is JsonArray { Count: 1 } content
            && content[0]?["type"]?.ToString() == "text"
            && content[0]?["text"]?.GetValue<string>().Length > 0
            && draft?["visibility"]?.ToString() == "private"
            && draft["distributions"] is JsonArray { Count: 0 }
            && draft["resumeId"]?.ToString() == "F1"
            && JsonNode.DeepEquals(draft["draftVersion"], 1)
            && draft["operationId"]?.GetValue<string>().Length > 0
            && draft["editorUrl"]?.ToString() == "https://app.tailorfolio.example/resumes/F1"
            && JsonNode.DeepEquals(draft["selected"], selection["selected"])
            && !ContainsRestrictedText(reply);
    }

    [Fact]
    public void OfflineExchangeMatchesReviewedSelectionAndReturnsOnlyAPrivateDraft()
    {
        Assert.Equal("POST /mcp HTTP/1.1", Block("3.3", language: "http").Split('\n')[0]);
        Assert.True(headers["Authorization"] == "Bearer <access-token>");
        Assert.Equal("application/json", headers["Content-Type"]);
        Assert.True(ValidCall());
        Assert.True(ValidReply());
    }

    [Theory]
    [InlineData("Mcp-Method", "tools/list")]
    [InlineData("Mcp-Name", "edit_resume")]
    [InlineData("MCP-Protocol-Version", "unsupported")]
    public void RejectsInconsistentRouting(string header, string value)
    {
        headers[header] = value;
        Assert.False(ValidCall());
    }

    [Theory]
    [InlineData("jsonrpc", "2.0")]
    [InlineData("id", "null")]
    [InlineData("id", "1.5")]
    [InlineData("method", "\"unknown\"")]
    public void RejectsMalformedJsonRpcCalls(string key, string value)
    {
        call[key] = JsonNode.Parse(value);
        Assert.False(ValidCall());
    }

    [Fact]
    public void RejectsMissingMetadataAndUnsupportedRevisionEvenWhenHeadersAgree()
    {
        var meta = call["params"]!["_meta"]!.AsObject();
        meta.Remove(Metadata + "protocolVersion");
        Assert.False(ValidCall());
        headers["MCP-Protocol-Version"] = "unsupported";
        meta[Metadata + "protocolVersion"] = "unsupported";
        Assert.False(ValidCall());
    }

    [Theory]
    [InlineData("publish", "true")]
    [InlineData("approveAll", "true")]
    [InlineData("includePrivateNotes", "true")]
    [InlineData("requestKey", "\"short\"")]
    [InlineData("template", "\"\"")]
    [InlineData("theme", "false")]
    [InlineData("pageGoal", "0")]
    [InlineData("pageGoal", "1.5")]
    public void ArgumentSchemaRejectsInvalidValuesAndUndeclaredAuthority(string key, string json)
    {
        var arguments = call["params"]!["arguments"]!.AsObject();
        arguments[key] = JsonNode.Parse(json);
        Assert.False(Arguments.Accepts(arguments));
    }

    [Fact]
    public void RejectsMissingOrSubstitutedSelection()
    {
        var arguments = call["params"]!["arguments"]!.AsObject();
        arguments.Remove("selectionId");
        Assert.False(Arguments.Accepts(arguments));
        arguments["selectionId"] = "another-selection";
        Assert.True(Arguments.Accepts(arguments));
        Assert.False(ValidCall());
    }

    [Fact]
    public void RetryCorrelatesANewTransportIdWithTheSameApplicationKey()
    {
        var key = call["params"]!["arguments"]!["requestKey"]?.ToString();
        call["id"] = 72;
        Assert.True(ValidCall());
        Assert.False(ValidReply());
        reply["id"] = 72;
        Assert.True(ValidReply());
        Assert.Equal(key, call["params"]!["arguments"]!["requestKey"]?.ToString());
    }

    [Fact]
    public void RejectsPublicationAndRestrictedResultsInEitherRepresentation()
    {
        var draft = reply["result"]!["structuredContent"]!;
        draft["distributions"] = new JsonArray("web");
        Assert.False(ValidReply());
        draft["distributions"] = new JsonArray();
        draft["selected"]!.AsArray().Add("P3");
        Assert.False(ValidReply());
        draft["selected"] = selection["selected"]!.DeepClone();
        Assert.True(ValidReply());
        reply["result"]!["content"]![0]!["text"] = Fixture()["restricted"]!["N1"]!["text"]!.DeepClone();
        Assert.False(ValidReply());
    }
}
