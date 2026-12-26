namespace TailorFolio.Application.Matching;

public enum Priority { Required = 1, Preferred }
public enum RequirementSetting { Any, Work, HandsOn, Coursework, Credential, CurrentCredential }
public enum EvidenceStatus { Unassessed, Supported, Related, NeedsConfirmation, Missing }

public sealed record Requirement(string Topic, Priority Priority, RequirementSetting Setting);
public sealed record Proposal(Requirement Requirement, bool NeedsReview);

/// <summary>Receives only authorized description text. Providers cannot return actions or applicant evidence.</summary>
public interface IJobParser
{
    Task<Proposal[]> ParseAsync(string description, CancellationToken token);
}

public sealed record Criterion(int Id, string Topic, Priority Priority, RequirementSetting Setting, bool NeedsReview)
{
    public bool HardCondition => Priority == Priority.Required && !NeedsReview;
    public EvidenceStatus Evidence { get; private init; } = EvidenceStatus.Unassessed;
    public bool? Uncovered => Evidence == EvidenceStatus.Unassessed ? null : Evidence != EvidenceStatus.Supported;

    /// <summary>Only use judgments from an authorized evidence search. An empty completed
    /// search is a gap, while an unsearched criterion has unknown coverage.</summary>
    public Criterion Assess(IEnumerable<EvidenceStatus> judgments)
    {
        var best = EvidenceStatus.Missing;
        foreach (var status in judgments)
        {
            if (status == EvidenceStatus.Supported) return this with { Evidence = status };
            if (status == EvidenceStatus.NeedsConfirmation ||
                (status == EvidenceStatus.Related && best == EvidenceStatus.Missing)) best = status;
        }
        return this with { Evidence = best };
    }
}

public sealed record RequirementReview(Guid ApplicationId, int DescriptionVersion, DateOnly AsOf, Criterion[] Criteria);

public sealed class InterpretRequirements(IJobParser parser)
{
    private const int MaxCriteria = 100;
    private const int MaxTopicLength = 300;

    public static Criterion[]? Manual(Requirement[] manual) =>
        manual.Length is 0 or > MaxCriteria ? null : Validate(manual.Select(item => new Proposal(item, false)).ToArray());

    /// <summary>Pass an authorized job revision. Null selects extraction, an explicit list replaces
    /// all suggestions without sharing job text. Invalid batches fail as a whole.</summary>
    public async Task<RequirementReview?> InterpretAsync(Revision<Job> job, Requirement[]? manual, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var description = job.Value.Description;
        if (manual is null && string.IsNullOrWhiteSpace(description)) return null;
        var criteria = manual != null ? Manual(manual) : Validate(await parser.ParseAsync(description!, token));
        token.ThrowIfCancellationRequested();
        return criteria is null ? null : new(job.Value.Id, job.Version, job.Value.Date, criteria);
    }

    private static Criterion[]? Validate(Proposal[] proposals)
    {
        if (proposals is null || proposals.Length > MaxCriteria) return null;
        var criteria = new List<Criterion>();
        foreach (var proposal in proposals)
        {
            if (proposal?.Requirement is not { } item || !Enum.IsDefined(item.Priority) ||
                !Enum.IsDefined(item.Setting) || string.IsNullOrWhiteSpace(item.Topic) ||
                item.Topic.Length > MaxTopicLength || item.Topic.Any(char.IsControl)) return null;
            criteria.Add(new(criteria.Count + 1, item.Topic.Trim(), item.Priority, item.Setting, proposal.NeedsReview));
        }
        return criteria.ToArray();
    }
}
