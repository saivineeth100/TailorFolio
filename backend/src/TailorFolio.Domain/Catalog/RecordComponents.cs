using System.Collections.Frozen;
using TailorFolio.Domain.Profiles;

namespace TailorFolio.Domain.Catalog;

public static class RecordComponents
{
    public static ComponentKey Project { get; } = new("project-record", 1);
    public static ComponentKey ProjectWithExplicitLinks { get; } = new("project-record", 2);

    private static readonly FrozenDictionary<ComponentKey, RecordKind> Registrations =
        new Dictionary<ComponentKey, RecordKind>
        {
            [new("about-record", 1)] = RecordKind.About,
            [new("contact-record", 1)] = RecordKind.Contact,
            [new("employment-record", 1)] = RecordKind.Employment,
            [new("achievement-record", 1)] = RecordKind.Achievement,
            [new("education-record", 1)] = RecordKind.Education,
            [new("course-record", 1)] = RecordKind.Course,
            [Project] = RecordKind.Project,
            [new("contribution-record", 1)] = RecordKind.Contribution,
            [new("skill-record", 1)] = RecordKind.Skill,
            [new("language-record", 1)] = RecordKind.Language,
            [new("certification-record", 1)] = RecordKind.Certification,
            [new("license-record", 1)] = RecordKind.License,
            [new("award-record", 1)] = RecordKind.Award,
            [new("publication-record", 1)] = RecordKind.Publication,
            [new("volunteering-record", 1)] = RecordKind.Volunteering,
            [new("custom-record", 1)] = RecordKind.Custom
        }.ToFrozenDictionary();

    public static IReadOnlyCollection<ComponentKey> Keys => Registrations.Keys;

    public static RecordKind? FindKind(ComponentKey key) => key == ProjectWithExplicitLinks
        ? RecordKind.Project : Registrations.TryGetValue(key, out var kind) ? kind : null;
}
