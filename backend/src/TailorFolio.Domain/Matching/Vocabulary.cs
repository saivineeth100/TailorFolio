namespace TailorFolio.Domain.Matching;

public enum Approval { Entered, Confirmed }
public sealed record Term(Guid Id, string Name, string[] Aliases);
public sealed record RecordTag(Guid Record, Guid Term, Approval Approval);

/// <summary>Only owner-entered or explicitly confirmed associations belong in this vocabulary.</summary>
public sealed record Vocabulary(Term[] Terms, RecordTag[] Tags)
{
    private const int MaxTerms = 5000;
    private const int MaxTags = 50000;
    private const int MaxAliases = 50;
    private const int MaxNameLength = 120;

    public static Vocabulary Empty => new([], []);

    private static string Normalize(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Normalize().ToUpperInvariant();

    public bool Valid()
    {
        if (Terms is null || Tags is null || Terms.Length > MaxTerms || Tags.Length > MaxTags) return false;
        var names = new HashSet<string>(StringComparer.Ordinal);
        var ids = new HashSet<Guid>();
        foreach (var term in Terms)
        {
            if (term is null || term.Id == Guid.Empty || !ids.Add(term.Id) || term.Aliases is null ||
                term.Aliases.Length > MaxAliases) return false;
            foreach (var name in term.Aliases.Prepend(term.Name))
                if (string.IsNullOrWhiteSpace(name) || name.Length > MaxNameLength || name.Contains('\0') ||
                    !names.Add(Normalize(name))) return false;
        }
        var seen = new HashSet<(Guid, Guid)>();
        return Tags.All(t => t is not null && t.Record != Guid.Empty && ids.Contains(t.Term) &&
            Enum.IsDefined(t.Approval) && seen.Add((t.Record, t.Term)));
    }

    public bool Equivalent(Vocabulary other)
    {
        var terms = Terms.ToDictionary(t => t.Id);
        return terms.Count == other.Terms.Length && Tags.ToHashSet().SetEquals(other.Tags) &&
            other.Terms.All(t => terms.TryGetValue(t.Id, out var saved) && saved.Name == t.Name &&
                saved.Aliases.ToHashSet().SetEquals(t.Aliases));
    }

    /// <summary>Compare validated snapshots, including changes to aliases of still-attached terms.</summary>
    public Guid[] Affected(Vocabulary next)
    {
        var old = Terms.ToDictionary(t => t.Id);
        var changed = next.Terms.Where(t => !old.TryGetValue(t.Id, out var previous) ||
            previous.Name != t.Name || !previous.Aliases.ToHashSet().SetEquals(t.Aliases)).Select(t => t.Id).ToHashSet();
        var links = Tags.ToHashSet();
        links.SymmetricExceptWith(next.Tags);
        return links.Concat(next.Tags.Where(t => changed.Contains(t.Term))).Select(t => t.Record).Distinct().Order().ToArray();
    }
}
