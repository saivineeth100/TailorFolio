using System.Collections.Immutable;
using TailorFolio.Domain.Profiles;

namespace TailorFolio.Persistence.Seeding;

internal static class LayoutSampleSeed
{
    internal sealed record Sample(RecordKind Kind, ImmutableDictionary<string, string> Fields);

    internal static Sample[] Create() =>
    [
        new(RecordKind.About, new Dictionary<string, string>
        {
            ["displayName"] = "Jordan Lee",
            ["headline"] = "Operations Analyst",
            ["location"] = "Portland, OR",
            ["summary"] = "Improves reporting and turns complex processes into clear, repeatable workflows.",
        }.ToImmutableDictionary()),
        new(RecordKind.Employment, new Dictionary<string, string>
        {
            ["title"] = "Operations Analyst",
            ["employer"] = "Harbor Studio",
            ["start"] = "2022",
            ["end"] = "2025",
        }.ToImmutableDictionary()),
        new(RecordKind.Employment, new Dictionary<string, string>
        {
            ["title"] = "Program Coordinator",
            ["employer"] = "Juniper Works",
            ["start"] = "2020",
            ["end"] = "2022",
        }.ToImmutableDictionary()),
        new(RecordKind.Project, new Dictionary<string, string>
        {
            ["name"] = "Inventory Dashboard",
            ["description"] = "Combined inventory and order reporting in one dashboard.",
        }.ToImmutableDictionary()),
        new(RecordKind.Certification, new Dictionary<string, string>
        {
            ["credential"] = "Data Analytics",
            ["issuer"] = "Bay Learning",
        }.ToImmutableDictionary()),
        new(RecordKind.Skill, new Dictionary<string, string>
        {
            ["label"] = "Data visualization",
        }.ToImmutableDictionary()),
        new(RecordKind.Skill, new Dictionary<string, string>
        {
            ["label"] = "Process mapping",
        }.ToImmutableDictionary()),
    ];
}
