using System.Globalization;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Matching;
using TailorFolio.Domain.Profiles;

namespace TailorFolio.Application.Matching;

public sealed record SearchFilters(bool Strict = false, Guid[]? Any = null, Guid[]? All = null,
    Guid[]? Excluded = null, RecordKind[]? Kinds = null, bool IncludeRelated = true, int? LastYears = null)
{
    private const int MaxTerms = 5000;

    public bool Valid() => (Any?.Length ?? 0) + (All?.Length ?? 0) + (Excluded?.Length ?? 0) <= MaxTerms &&
        (Kinds is null || Kinds.All(Enum.IsDefined)) && LastYears is null or > 0 and <= 100;
}

public sealed record SearchRequest(int DescriptionVersion, Requirement[] Criteria, SearchFilters? Filters = null);
public sealed record SearchResult(Guid ApplicationId, int DescriptionVersion, DateOnly AsOf, Assessment[] Assessments);
public sealed record Assessment(Criterion Criterion, Match[] Matches);
public enum CredentialState { Unknown, Future, Uncertain, Current, NonExpiring, Expired }
public sealed record Match(Guid Record, string? Field, EvidenceStatus Status, string Reason, CredentialState? Validity);

public interface IEvidenceSearch
{
    Task<SearchResult?> SearchDraftAsync(Owner owner, Guid draft, SearchRequest request, CancellationToken token);
    Task<SearchResult?> SearchAsync(Owner owner, Guid application, SearchRequest request, CancellationToken token);
    Task<SearchResult?> SearchAsync(Delegation caller, Guid application, SearchRequest request, CancellationToken token);
}

/// <summary>One current record with only the fields permitted for this search.</summary>
public sealed record SearchRecord(Guid Id, RecordKind Kind, EvidenceSetting Setting, Dictionary<string, string> Fields, bool AllowVocabulary = true);

public static class Ranking
{
    private sealed record Candidate(SearchRecord Record, bool Pinned, bool Preferred, int Preference, HashSet<Guid> Tags, DateOnly? Recent);
    private sealed record Ranked(Candidate Candidate, Match Match, bool Direct);

    /// <summary>Use an authorized snapshot. Relationship paths never count as separate contributions.</summary>
    public static Assessment[] Evaluate(RequirementReview review, IEnumerable<SearchRecord> records,
        Vocabulary vocabulary, SearchFilters filters, CancellationToken token, DraftPreferences? preferences = null)
    {
        var tags = vocabulary.Tags.ToLookup(t => t.Record, t => t.Term);
        var preferred = (filters.Any ?? []).Union(filters.All ?? []).ToHashSet();
        var excluded = (filters.Excluded ?? []).ToHashSet();
        var pins = preferences?.Pinned.ToHashSet();
        var recordPreferences = preferences?.Preferred.ToHashSet();
        var candidates = new List<Candidate>();
        foreach (var record in records.DistinctBy(r => r.Id))
        {
            token.ThrowIfCancellationRequested();
            if (filters.Kinds is { Length: > 0 } kinds && !kinds.Contains(record.Kind)) continue;
            if (!record.AllowVocabulary && excluded.Count > 0) continue;
            var links = tags[record.Id].ToHashSet();
            if (links.Overlaps(excluded) || filters.Strict &&
                (filters.Any is { Length: > 0 } any && !links.Overlaps(any) || !links.IsSupersetOf(filters.All ?? []))) continue;
            candidates.Add(new(record, pins?.Contains(record.Id) == true, recordPreferences?.Contains(record.Id) == true,
                links.Count(preferred.Contains), links, Recent(record, review.AsOf)));
        }

        var names = vocabulary.Terms.SelectMany(t => t.Aliases.Prepend(t.Name).Select(name => (name, t)))
            .ToDictionary(pair => pair.name, pair => pair.t, StringComparer.OrdinalIgnoreCase);
        Assessment Assess(Criterion criterion)
        {
            var term = names.GetValueOrDefault(criterion.Topic);
            var aliases = term?.Aliases.Prepend(term.Name).Where(name =>
                !name.Equals(criterion.Topic, StringComparison.OrdinalIgnoreCase)).ToArray() ?? [];
            var ranked = new List<Ranked>();
            foreach (var candidate in candidates)
            {
                token.ThrowIfCancellationRequested();
                var match = Judge(candidate, criterion, term, aliases, review.AsOf, filters.LastYears);
                if (match != null) ranked.Add(match);
            }
            var assessed = criterion.Assess(ranked.Select(x => x.Match.Status));
            var matches = ranked.Where(x => filters.IncludeRelated || x.Match.Status != EvidenceStatus.Related)
                .OrderBy(x => StatusOrder(x.Match.Status))
                .ThenByDescending(x => x.Candidate.Pinned)
                .ThenByDescending(x => x.Candidate.Record.Kind is RecordKind.Contribution or RecordKind.Achievement)
                .ThenByDescending(x => x.Direct)
                .ThenByDescending(x => x.Candidate.Preferred).ThenByDescending(x => x.Candidate.Preference)
                .ThenByDescending(x => x.Candidate.Recent).ThenBy(x => x.Match.Record)
                .Select(x => x.Match).ToArray();
            return new(assessed, matches);
        }
        return review.Criteria.Select(Assess).ToArray();
    }

    private static int StatusOrder(EvidenceStatus status) => status switch
    {
        EvidenceStatus.Supported => 0,
        EvidenceStatus.NeedsConfirmation => 1,
        _ => 2
    };

    private static bool Contains(string text, string topic)
    {
        var start = 0;
        while (start < text.Length)
        {
            var index = text.IndexOf(topic, start, StringComparison.OrdinalIgnoreCase);
            if (index < 0) break;
            var end = index + topic.Length;
            if ((index == 0 || !char.IsLetterOrDigit(text[index - 1])) &&
                (end == text.Length || !char.IsLetterOrDigit(text[end]))) return true;
            start = index + 1;
        }
        return false;
    }

    private static Ranked? Judge(Candidate candidate, Criterion criterion, Term? term, string[] aliases,
        DateOnly date, int? years)
    {
        var record = candidate.Record;
        var validity = Validity(record, date);
        var best = record.Fields
            .Select(f => (Field: f, Direct: Contains(f.Value, criterion.Topic)))
            .Where(x => x.Direct || record.AllowVocabulary && aliases.Any(name => Contains(x.Field.Value, name)))
            .OrderBy(x => StatusOrder(Classify(record, criterion.Setting, x.Field.Key, validity).Item1))
            .ThenByDescending(x => x.Direct)
            .ThenBy(x => x.Field.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        var field = best.Field.Key;
        var direct = best.Direct;
        if (field is null && (term == null || !candidate.Tags.Contains(term.Id))) return null;
        var source = direct ? "Matching field" : field != null ? "Approved alias in field" : "Confirmed tag only";
        var (status, explanation) = Classify(record, criterion.Setting, field, validity);
        if (years is int span && status == EvidenceStatus.Supported)
        {
            var since = date.AddYears(-Math.Min(span, date.Year - 1));
            var last = Last(record);
            var start = record.Fields.GetValueOrDefault("start");
            var ongoing = record.Fields.GetValueOrDefault("ongoing") == "true";
            // A valid interval cannot end before its start, even when the end only specifies a year.
            var startInWindow = start != null && Bound(start, false) >= since && Bound(start, true) <= date;
            if (start != null && Bound(start, false) > date ||
                !ongoing && last != null && Bound(last, true) < since)
                (status, explanation) = (EvidenceStatus.Related, "Outside the requested period");
            else if (candidate.Recent is not { } recent || recent < since && !startInWindow ||
                (last != null && Bound(last, true) > date && (start == null || Bound(start, true) > date)))
                (status, explanation) = (EvidenceStatus.NeedsConfirmation, "Time window needs confirmation");
        }
        var reason = $"{source}. {explanation}." + (candidate.Pinned ? " Pinned in draft." : "") +
            (candidate.Preferred ? " Preferred in draft." : "") + (candidate.Preference > 0 ? " Preferred tag." : "");
        return new(candidate, new(record.Id, field, status, reason, validity), direct);
    }

    private static (EvidenceStatus, string) Classify(SearchRecord record, RequirementSetting setting,
        string? field, CredentialState? validity)
    {
        if (field is null or "skills" or "alias" or "technologies" or "topics")
            return (EvidenceStatus.Related, "Terminology alone cannot establish experience");
        var course = record.Kind == RecordKind.Course || field == "coursework" || record.Setting == EvidenceSetting.AssessedCourse;
        if (setting is RequirementSetting.Credential or RequirementSetting.CurrentCredential)
        {
            if (validity is null || field != "credential") return (EvidenceStatus.Related, "Credential not established");
            if (validity == CredentialState.Future || setting == RequirementSetting.CurrentCredential && validity == CredentialState.Expired)
                return (EvidenceStatus.Related, "Credential outside validity period");
            if (validity == CredentialState.Uncertain || setting == RequirementSetting.CurrentCredential && validity == CredentialState.Unknown)
                return (EvidenceStatus.NeedsConfirmation, "Credential dates need confirmation");
            return (EvidenceStatus.Supported, "Matching credential");
        }
        if (setting == RequirementSetting.Coursework)
            return course ? (EvidenceStatus.Supported, "Coursework") : (EvidenceStatus.Related, "Coursework not established");
        if (setting == RequirementSetting.Any) return (EvidenceStatus.Supported, "Matching record");
        if (course || validity != null || record.Setting is EvidenceSetting.Certificate or EvidenceSetting.SelfStudy)
            return (EvidenceStatus.Related, "Study or credentials alone cannot establish practice");
        var work = record.Kind == RecordKind.Employment || record.Setting == EvidenceSetting.PaidWork;
        var practice = record.Kind is RecordKind.Project or RecordKind.Achievement or RecordKind.Contribution or RecordKind.Volunteering;
        if ((!work && (!practice || setting == RequirementSetting.Work)) ||
            field is not ("text" or "overview" or "responsibilities" or "approach" or "outcome" or "duties" or "impact" or "result" or "ownership"))
            return (EvidenceStatus.Related, "Requested work setting not established");
        return (EvidenceStatus.Supported, work ? "Work evidence" : "Practical contribution");
    }

    private static DateOnly Bound(string value, bool upper)
    {
        var first = DateOnly.ParseExact(value.Length switch { 4 => value + "-01-01", 7 => value + "-01", _ => value },
            "yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (!upper || value.Length == 10) return first;
        return value.Length == 4 ? new(first.Year, 12, 31) :
            new(first.Year, first.Month, DateTime.DaysInMonth(first.Year, first.Month));
    }

    private static string? Last(SearchRecord record) => record.Fields.GetValueOrDefault("lastUsed") ??
        record.Fields.GetValueOrDefault("end") ?? record.Fields.GetValueOrDefault("start") ?? record.Fields.GetValueOrDefault("issued");

    private static DateOnly? Recent(SearchRecord record, DateOnly date) =>
        record.Fields.GetValueOrDefault("ongoing") == "true" ? date : Last(record) is { } last ? Bound(last, false) : null;

    private static CredentialState? Validity(SearchRecord record, DateOnly date)
    {
        if (record.Kind is not (RecordKind.Certification or RecordKind.License)) return null;
        if (!record.Fields.TryGetValue("issued", out var issued)) return CredentialState.Unknown;
        if (Bound(issued, false) > date) return CredentialState.Future;
        if (Bound(issued, true) > date) return CredentialState.Uncertain;
        if (record.Fields.GetValueOrDefault("nonExpiring") == "true") return CredentialState.NonExpiring;
        if (!record.Fields.TryGetValue("expiry", out var expiry)) return CredentialState.Unknown;
        if (Bound(expiry, true) < date) return CredentialState.Expired;
        return Bound(expiry, false) < date ? CredentialState.Uncertain : CredentialState.Current;
    }
}
