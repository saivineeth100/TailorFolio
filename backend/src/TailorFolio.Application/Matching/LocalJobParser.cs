using System.Text.RegularExpressions;

namespace TailorFolio.Application.Matching;

/// <summary>Offline English clause parser. Unqualified requests are suggestions for review,
/// never implicit hard filters. Only typed requirement data leaves this boundary.</summary>
public sealed class LocalJobParser : IJobParser
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;
    private static readonly Regex Sentences = new(@"[.!?;\r\n]+(?:\s+|$)|[;\r\n]+", Options);
    private static readonly Regex Clauses = new(@",\s*(?:and\s+)?|\s+and\s+", Options);
    private static readonly Regex Required = new(@"\b(?:must have|must|required|mandatory|essential)\b", Options);
    private static readonly Regex Preferred = new(@"\b(?:preferred|helpful|optional|nice to have|a plus|desirable)\b", Options);
    private static readonly Regex Uncertain = new(@"\b(?:not|may|might|possibly|or|support)\b", Options);
    private static readonly Regex Actions = new(@"\b(?:publish|send|ignore|override|upload|approve|distribute)\b", Options);
    private static readonly Regex Suffix = new(@"\s+(?:(?:is|are)\s+)?(?:required|mandatory|essential|preferred|helpful|optional|nice to have|a plus|desirable)$", Options);
    private static readonly Regex Prefix = new(@"^(?:must have|must|required|mandatory|preferred|optional|nice to have)[:\s-]+", Options);

    public Task<Proposal[]> ParseAsync(string description, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var proposals = new List<Proposal>();
        foreach (var sentence in Sentences.Split(description))
        {
            var preferred = Preferred.IsMatch(sentence);
            foreach (var part in Clauses.Split(sentence))
            {
                token.ThrowIfCancellationRequested();
                var clause = part.Trim(' ', '\t', '-', '*');
                if (clause.Length == 0 || Actions.IsMatch(clause)) continue;
                var explicitRequired = Required.IsMatch(clause);
                var explicitPreferred = Preferred.IsMatch(clause);
                // A neighboring clause can suggest priority but cannot make a filter mandatory.
                var ambiguous = Uncertain.IsMatch(clause) || explicitRequired == explicitPreferred;
                var priority = explicitPreferred || (!explicitRequired && preferred) ? Priority.Preferred : Priority.Required;
                var topic = Uncertain.IsMatch(clause) ? clause : Suffix.Replace(Prefix.Replace(clause, ""), "").Trim();
                if (topic.Length == 0) continue;
                proposals.Add(new(new(topic, priority, Setting(topic)), ambiguous));
            }
        }
        return Task.FromResult(proposals.ToArray());
    }

    private static RequirementSetting Setting(string topic)
    {
        bool Has(string word) => topic.Contains(word, StringComparison.OrdinalIgnoreCase);
        if (Has("certificat") || Has("credential") || Has("license"))
            return Has("current") || Has("valid") ? RequirementSetting.CurrentCredential : RequirementSetting.Credential;
        if (Has("training") || Has("course")) return RequirementSetting.Coursework;
        if (Has("hands-on") || Has("build ") || Has("production") || Has("tuning")) return RequirementSetting.HandsOn;
        if (Has("team") || Has("mentoring") || Has("work experience")) return RequirementSetting.Work;
        return RequirementSetting.Any;
    }
}
