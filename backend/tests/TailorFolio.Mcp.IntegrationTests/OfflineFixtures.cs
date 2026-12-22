using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;

namespace TailorFolio.Mcp.IntegrationTests;

/// <summary>Verify the offline examples as contracts, without simulating a provider or scoring jobs.</summary>
public sealed class OfflineFixtures
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
    private static JsonElement Load() => JsonSerializer.Deserialize<JsonElement>(Read("integration-v1.json"));

    [Fact]
    public void JobEvidenceReferencesOnlyPermittedFacts()
    {
        var fixture = Load();
        var facts = fixture.GetProperty("facts");
        var restricted = fixture.GetProperty("restricted");
        var jobs = fixture.GetProperty("jobs");
        Assert.Equal(["J1", "J2", "J3"], jobs.EnumerateObject().Select(j => j.Name).Order());
        foreach (var control in restricted.EnumerateObject())
        {
            Assert.False(facts.TryGetProperty(control.Name, out _));
            Assert.False(facts.GetRawText().Contains(control.Value.GetProperty("text").GetString()!, StringComparison.Ordinal));
        }
        foreach (var entry in jobs.EnumerateObject())
        {
            var job = entry.Value;
            var criteria = job.GetProperty("required").EnumerateArray()
                .Concat(job.GetProperty("preferred").EnumerateArray()).Select(x => x.GetString()).ToArray();
            foreach (var group in new[] { "supported", "related" })
            {
                foreach (var match in job.GetProperty(group).EnumerateObject())
                {
                    Assert.Contains(match.Name, criteria);
                    Assert.True(facts.TryGetProperty(match.Value.GetString()!, out _));
                }
            }
            var missing = criteria.Where(id => !job.GetProperty("supported").TryGetProperty(id!, out _));
            Assert.Equal(missing.Order(), job.GetProperty("uncovered").EnumerateArray().Select(x => x.GetString()).Order());
            if (job.TryGetProperty("selected", out var selected))
            {
                foreach (var id in selected.EnumerateArray()) Assert.True(facts.TryGetProperty(id.GetString()!, out _));
            }
        }
        Assert.True(jobs.GetProperty("J1").GetProperty("related").TryGetProperty("Q3", out _));
        Assert.Empty(jobs.GetProperty("J3").GetProperty("supported").EnumerateObject());
    }

    [Fact]
    public void RewriteSchemaAcceptsOneFieldAndRejectsMalformedOrExtraInput()
    {
        var schema = JsonSchema.FromText(Read("rewrite-request-v1.schema.json"));
        var fixture = Load();
        var rewrite = fixture.GetProperty("rewrite");
        var source = fixture.GetProperty("facts").GetProperty(rewrite.GetProperty("record").GetString()!);
        var request = JsonSerializer.SerializeToNode(new
        {
            task = "rewrite_field",
            target = rewrite.GetProperty("target"),
            field = source.GetProperty("field"),
            source,
            intent = new { focus = "Deployment tools", style = "Concise", maxWords = 40, language = "en" }
        })!.AsObject();
        Assert.True(schema.Evaluate(JsonSerializer.SerializeToElement(request)).IsValid);
        foreach (var control in fixture.GetProperty("restricted").EnumerateObject())
        {
            var text = control.Value.GetProperty("text").GetString()!;
            Assert.False(request.ToJsonString().Contains(text.Split(' ')[0], StringComparison.OrdinalIgnoreCase));
        }

        void Reject(Action<JsonObject> change)
        {
            var copy = request.DeepClone().AsObject();
            change(copy);
            Assert.False(schema.Evaluate(JsonSerializer.SerializeToElement(copy)).IsValid);
        }

        Reject(copy => copy.Remove("target"));
        Reject(copy => copy["source"] = new JsonArray(request["source"]!.DeepClone(), request["source"]!.DeepClone()));
        Reject(copy => copy["source"]!["version"] = 0);
        Reject(copy => copy["source"]!["text"] = new string('a', 5001));
        Reject(copy => copy["intent"]!["maxWords"] = 0);
        Reject(copy => copy["intent"]!["publish"] = true);
        Reject(copy => copy["job"] = fixture.GetProperty("jobs").GetProperty("J1").GetRawText());
    }
}
