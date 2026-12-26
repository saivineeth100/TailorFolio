using System.Globalization;

namespace TailorFolio.Domain.Profiles;

public enum RecordKind
{
    About, Contact, Employment, Achievement, Education, Course, Project, Contribution,
    Skill, Language, Certification, License, Award, Publication, Volunteering, Custom
}

public enum Visibility { Private, Hidden, Eligible }

/// <summary>Use a stable custom.* key independent of the editable label.</summary>
public sealed record ProfileField(string Key, string Value, Visibility Visibility = Visibility.Private,
    bool ManualOnly = false, string? Label = null, bool Descriptive = false);

public static class ProfileRules
{
    private static readonly Dictionary<RecordKind, string[]> Fields = new()
    {
        [RecordKind.About] = ["displayName", "headline", "location", "summary", "objective", "email", "phone", "website", "social"],
        [RecordKind.Contact] = ["label", "email", "phone", "website", "social", "location"],
        [RecordKind.Employment] = ["employer", "title", "location", "workType", "overview", "responsibilities", "skills", "ownership", "scope"],
        [RecordKind.Achievement] = ["text", "result", "unit", "skills", "alternative"],
        [RecordKind.Education] = ["institution", "credential", "field", "grade", "coursework", "honors", "status", "thesis"],
        [RecordKind.Course] = ["title", "institution", "description", "outcomes", "modules", "grade"],
        [RecordKind.Project] = ["name", "subtitle", "purpose", "overview", "role", "technologies", "problem", "approach", "outcome", "collaborators", "links", "caption"],
        [RecordKind.Contribution] = ["text", "result", "unit", "skills"],
        [RecordKind.Skill] = ["label", "category", "proficiency", "example", "alias"],
        [RecordKind.Language] = ["label", "category", "proficiency", "example", "alias"],
        [RecordKind.Certification] = ["credential", "issuer", "issued", "expiry", "nonExpiring", "renewal", "credentialId", "verificationUrl", "description", "topics", "assessment", "relevance"],
        [RecordKind.Award] = ["title", "body", "significance", "links"],
        [RecordKind.Publication] = ["title", "authors", "publisher", "identifier", "abstract", "contribution", "citation", "links"],
        [RecordKind.Volunteering] = ["organization", "role", "summary", "duties", "impact", "links"],
        [RecordKind.Custom] = ["title", "heading", "text", "links"]
    };

    public static bool AllowsParent(RecordKind child, RecordKind parent) => (child, parent) is
        (RecordKind.Achievement, RecordKind.Employment or RecordKind.Project or RecordKind.Volunteering) or
        (RecordKind.Contribution, RecordKind.Project) or (RecordKind.Course, RecordKind.Education);

    public static bool IsStandardField(RecordKind kind, string key) =>
        Fields.TryGetValue(kind == RecordKind.License ? RecordKind.Certification : kind, out var allowed) &&
        IsStandardField(allowed, key);

    public static IEnumerable<string> StandardFields(RecordKind kind) =>
        Fields.GetValueOrDefault(kind == RecordKind.License ? RecordKind.Certification : kind, [])
            .Concat(["start", "end", "ongoing", "lastUsed"]);

    private static bool IsStandardField(string[] allowed, string key) =>
        key is "start" or "end" or "ongoing" or "context" or "lastUsed" || allowed.Contains(key);

    /// <summary>
    /// Shared by draft edits, wording options and editable component slots.
    /// Only custom fields use the owner's descriptive flag. Standard fields follow PR-19.
    /// </summary>
    public static bool AllowsDraftWording(RecordKind kind, string key, bool descriptive) => kind switch
    {
        _ when key.StartsWith("custom.", StringComparison.Ordinal) => descriptive,
        RecordKind.About => key is "headline" or "summary" or "objective",
        RecordKind.Contact => key == "label",
        RecordKind.Employment => key is "overview" or "responsibilities",
        RecordKind.Achievement or RecordKind.Contribution => key is "text" or "alternative",
        RecordKind.Education => key is "coursework" or "thesis",
        RecordKind.Course => key is "description" or "outcomes" or "modules",
        RecordKind.Project => key is "subtitle" or "purpose" or "overview" or "problem" or "approach" or "outcome" or "caption",
        RecordKind.Skill or RecordKind.Language => key is "category" or "alias" or "example",
        RecordKind.Certification or RecordKind.License => key is "description" or "topics" or "assessment" or "relevance",
        RecordKind.Award => key == "significance",
        RecordKind.Publication => key is "abstract" or "contribution" or "citation",
        RecordKind.Volunteering => key is "summary" or "duties" or "impact",
        RecordKind.Custom => key is "heading" or "text",
        _ => false
    };

    public static bool Valid(RecordKind kind, IReadOnlyList<ProfileField> fields)
    {
        if (kind == RecordKind.License) kind = RecordKind.Certification;
        if (!Fields.TryGetValue(kind, out var allowed) || fields.Count > 100) return false;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            if (field is null || !Text(field.Key, 80) || !Text(field.Value, 16000) ||
                !Enum.IsDefined(field.Visibility) || !values.TryAdd(field.Key, field.Value)) return false;
            if (field.Key.StartsWith("custom.", StringComparison.Ordinal))
            {
                if (field.Key.Length == 7 || !Text(field.Label, 120)) return false;
                continue;
            }
            if (field.Label is not null || field.Descriptive) return false;
            if (field.Key is "notes" or "evidence")
            {
                if (field.Visibility != Visibility.Private) return false;
            }
            else if (!IsStandardField(allowed, field.Key)) return false;
            if (field.Key is "start" or "end" or "issued" or "expiry" or "renewal" or "lastUsed" &&
                !ValidDate(field.Value)) return false;
            if (field.Key is "ongoing" or "nonExpiring" && field.Value is not ("true" or "false")) return false;
        }
        return Range(values, "start", "end", "ongoing") && Range(values, "issued", "expiry", "nonExpiring");
    }

    private static bool Text(string? value, int max) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Contains('\0');

    // Keep ISO precision in storage. A missing month or day never becomes a user fact.
    private static bool ValidDate(string value) => value.Length switch
    {
        4 => DateOnly.TryParseExact(value + "-01-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        7 => DateOnly.TryParseExact(value + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        10 => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        _ => false
    };

    private static bool Range(Dictionary<string, string> fields, string start, string end, string open)
    {
        if (!fields.TryGetValue(end, out var until)) return true;
        if (fields.GetValueOrDefault(open) == "true") return false;
        if (!fields.TryGetValue(start, out var from)) return true;
        return string.CompareOrdinal(from, 0, until, 0, Math.Min(from.Length, until.Length)) <= 0;
    }
}
