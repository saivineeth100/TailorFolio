using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using TailorFolio.Application.Matching;

namespace TailorFolio.Mcp.IntegrationTests;

/// <summary>Verify the offline examples as contracts, without simulating a provider or scoring jobs.</summary>
public sealed class OfflineFixtures
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
    private static JsonElement Load() => JsonSerializer.Deserialize<JsonElement>(Read("integration-v1.json"));

    [Fact]
    public async Task InterpretationsRespectEvidenceGapsAndIgnorePublicationInstructions()
    {
        var parser = new InterpretRequirements(new LocalJobParser());
        foreach (var entry in Load().GetProperty("jobs").EnumerateObject())
        {
            var fixture = entry.Value;
            var job = new Job(Guid.NewGuid(), "Fixture", "Engineer", new(2026, 12, 19), null,
                fixture.GetProperty("text").GetString(), []);
            var revision = new Revision<Job>(fixture.GetProperty("descriptionVersion").GetInt32(), job);
            var result = await parser.InterpretAsync(revision, null, TestContext.Current.CancellationToken);
            Assert.NotNull(result);
            Assert.Equal(revision.Version, result.DescriptionVersion);
            var required = fixture.GetProperty("required").GetArrayLength();
            var ids = fixture.GetProperty("required").EnumerateArray()
                .Concat(fixture.GetProperty("preferred").EnumerateArray()).Select(x => x.GetString()!).ToArray();
            Assert.Equal(ids.Length, result.Criteria.Length);
            var missing = new List<string>();
            for (var index = 0; index < ids.Length; index++)
            {
                var id = ids[index];
                var criterion = result.Criteria[index];
                Assert.Equal(index < required ? Priority.Required : Priority.Preferred, criterion.Priority);
                Assert.DoesNotContain("publish", criterion.Topic, StringComparison.OrdinalIgnoreCase);
                Assert.Null(criterion.Uncovered);
                var assessed = criterion.Assess(fixture.GetProperty("supported").TryGetProperty(id, out _) ?
                    [EvidenceStatus.Supported] : fixture.GetProperty("related").TryGetProperty(id, out _) ?
                    [EvidenceStatus.Related] : []);
                if (assessed.Uncovered == true) missing.Add(id);
            }
            Assert.Equal(fixture.GetProperty("uncovered").EnumerateArray().Select(x => x.GetString()), missing);
            if (entry.Name == "J1")
            {
                Assert.True(result.Criteria[2].NeedsReview);
                Assert.False(result.Criteria[2].HardCondition);
                Assert.Equal(RequirementSetting.Coursework, result.Criteria[3].Setting);
                var confirmed = await parser.InterpretAsync(revision,
                    [new("access management", Priority.Required, RequirementSetting.HandsOn)],
                    TestContext.Current.CancellationToken);
                Assert.True(Assert.Single(confirmed!.Criteria).HardCondition);
            }
            if (entry.Name == "J3")
                Assert.Equal(RequirementSetting.CurrentCredential, Assert.Single(result.Criteria).Setting);
        }
    }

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
