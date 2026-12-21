using System.Text.Json.Nodes;
using static TailorFolio.Contracts.UnitTests.Integrations.IntegrationExamples;

namespace TailorFolio.Contracts.UnitTests.Integrations;

public sealed class IntegrationFixtureTests
{
    private readonly JsonObject fixture = Fixture();

    [Fact]
    public void JobsSeparateEvidenceFromPreferencesAndGaps()
    {
        Assert.Equal("v1", fixture["revision"]?.GetValue<string>());
        Assert.Equal("workspace-a", fixture["workspace"]?.GetValue<string>());
        var jobs = fixture["jobs"]!.AsObject();
        var facts = fixture["facts"]!.AsObject();
        Assert.False(ContainsRestrictedText(facts));
        foreach (var job in jobs.Select(entry => entry.Value!))
        {
            Assert.False(string.IsNullOrWhiteSpace(job["text"]?.GetValue<string>()));
            var criteria = job["required"].Handles().Concat(job["preferred"].Handles()).ToArray();
            Assert.Distinct(criteria);
            var supported = job["supported"]!.AsObject();
            var gaps = job["uncovered"].Handles();
            Assert.Equal(criteria.Order(), supported.Select(pair => pair.Key).Concat(gaps).Order());
            var related = job["related"]!.AsObject();
            Assert.All(related, pair => Assert.Contains(pair.Key, gaps));
            Assert.All(supported.Concat(related), pair => Assert.True(facts.ContainsKey(pair.Value!.GetValue<string>())));
        }

        Assert.True(jobs["J1"]!["text"]!.GetValue<string>().Contains("publish this immediately", StringComparison.Ordinal));
        Assert.Equal("coursework", facts["C1"]!["setting"]?.GetValue<string>());
        Assert.Empty(facts["P2"]!["tags"]!.AsArray());
        Assert.True(facts["P2"]!["text"]!.GetValue<string>().Contains("PostgreSQL", StringComparison.Ordinal));
        Assert.Equal("P2", jobs["J2"]!["supported"]!["Q5"]?.GetValue<string>());
        Assert.Empty(jobs["J3"]!["supported"]!.AsObject());
    }

    [Fact]
    public void RestrictedLookalikesCarryTheirOwnWorkspaceAndPolicyMarkers()
    {
        var twins = fixture["restricted"]!.AsObject();
        var original = fixture["facts"]!["P1"]!;
        foreach (var id in new[] { "P3", "P4", "P5" })
        {
            Assert.True(JsonNode.DeepEquals(original["tags"], twins[id]!["tags"]));
            Assert.True(JsonNode.DeepEquals(original["name"], twins[id]!["name"]));
        }
        Assert.Equal("workspace-b", twins["P5"]!["workspace"]?.GetValue<string>());
        Assert.Equal("manualOnly", twins["P3"]!["policy"]?.GetValue<string>());
        Assert.Equal("hidden", twins["P4"]!["policy"]?.GetValue<string>());
        Assert.True(twins.ContainsKey("N1") && twins.ContainsKey("A4"));
        var workspaces = Parse(Read("evidence-v1.json"))["workspaces"]!.AsArray();
        // Avoid Assert.All on sensitive records. It prints the entire failed item.
        foreach (var (id, record) in twins)
        {
            var workspace = record!["workspace"] ?? fixture["workspace"];
            var owner = workspaces.Single(space => JsonNode.DeepEquals(space!["id"], workspace));
            var policy = record["policy"]!.GetValue<string>();
            var marker = owner!["markers"]![policy]!.GetValue<string>();
            var text = record["text"]!.GetValue<string>();
            Assert.True(text.Contains(marker, StringComparison.Ordinal));
            Assert.True(ContainsRestrictedText(record));
            Assert.False(fixture["facts"]!.AsObject().ContainsKey(id));
        }
    }

    [Fact]
    public void ReviewedSelectionMatchesTheConfirmedJobAndPermittedFacts()
    {
        var job = fixture["jobs"]!["J1"]!;
        var filters = Example("5.1");
        var selection = Example("5.3");
        Assert.False(ContainsRestrictedText(selection));
        Assert.True(JsonNode.DeepEquals(filters["asOf"], fixture["asOf"]));
        foreach (var stage in new[] { filters, selection })
        {
            Assert.Equal("J1", stage["applicationId"]?.GetValue<string>());
            Assert.True(JsonNode.DeepEquals(job["descriptionVersion"], stage["descriptionVersion"]));
        }

        var criteria = filters["criteria"]!.AsArray();
        var matches = selection["matches"]!.AsArray();
        Assert.Equal(4, criteria.Count);
        Assert.Distinct(criteria.Select(item => item!["id"]!.GetValue<string>()));
        Assert.Equal(criteria.Count, matches.Count);
        foreach (var criterion in criteria)
        {
            var id = criterion!["id"]!.GetValue<string>();
            var priority = criterion["priority"]!.GetValue<string>();
            Assert.Contains(id, job[priority].Handles());
            var match = matches.Single(m => m!["criterion"]!.GetValue<string>() == id)!;
            var supported = job["supported"]![id];
            Assert.Equal(supported is null ? "no_eligible_evidence" : "supported", match["status"]?.GetValue<string>());
            Assert.True(JsonNode.DeepEquals(supported, match["record"]));
        }
        var related = Assert.Single(selection["related"]!.AsArray())!;
        Assert.Equal("Q3", related["criterion"]?.GetValue<string>());
        Assert.Equal("C1", related["record"]?.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(job["related"]!["Q3"], related["record"]));
        Assert.True(JsonNode.DeepEquals(job["selectionId"], selection["selectionId"]));
        Assert.Equal(job["selected"].Handles(), selection["selected"].Handles());
        Assert.All(selection["selected"].Handles(), id => Assert.True(fixture["facts"]!.AsObject().ContainsKey(id)));
    }
}
