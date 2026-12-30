namespace TailorFolio.Application.Engagement;

public enum EngagementClass { Unknown, LikelyHuman, SuspectedAutomation, Excluded }
public enum AutomationKind { SecurityScanner, LinkPreview, OtherCrawler }

public enum ClassificationReason
{
    InternalActivity,
    SurfaceUnvalidated,
    ConflictingEvidence,
    ScannerPattern,
    KnownPreview,
    KnownCrawler,
    ForegroundActivation,
    AmbiguousRequest,
    NoCorroboratingSignal
}

[Flags]
public enum EngagementEvidence
{
    None = 0,
    Internal = 1,
    CorrelatedForegroundActivation = 2,
    ScannerIndicator = 4,
    CrossOccurrenceBurst = 8,
    KnownPreview = 16,
    KnownCrawler = 32,
    AmbiguousRequest = 64
}

public sealed record ClassificationDecision(string RuleVersion, EngagementClass Classification,
    ClassificationReason Reason, DateTimeOffset DecidedAt, AutomationKind? Automation = null);

/// <summary>Classifies bounded server-derived evidence under the approval for its collection surface.</summary>
public static class EngagementClassifier
{
    public const string RuleVersion = "rules-1";

    public static ClassificationDecision Decide(EngagementEvidence evidence, DateTimeOffset decidedAt,
        bool surfaceValidated = false)
    {
        decidedAt = decidedAt.ToUniversalTime();
        if (evidence.HasFlag(EngagementEvidence.Internal))
            return new(RuleVersion, EngagementClass.Excluded, ClassificationReason.InternalActivity, decidedAt);
        if (!surfaceValidated)
            return new(RuleVersion, EngagementClass.Unknown, ClassificationReason.SurfaceUnvalidated, decidedAt);

        var human = evidence.HasFlag(EngagementEvidence.CorrelatedForegroundActivation);
        var scanner = evidence.HasFlag(EngagementEvidence.ScannerIndicator | EngagementEvidence.CrossOccurrenceBurst);
        var preview = evidence.HasFlag(EngagementEvidence.KnownPreview);
        var crawler = evidence.HasFlag(EngagementEvidence.KnownCrawler);
        var ambiguous = evidence.HasFlag(EngagementEvidence.AmbiguousRequest);
        const EngagementEvidence automationIndicators = EngagementEvidence.ScannerIndicator |
            EngagementEvidence.KnownPreview | EngagementEvidence.KnownCrawler;
        if (human && (ambiguous || (evidence & automationIndicators) != 0))
            return new(RuleVersion, EngagementClass.Unknown, ClassificationReason.ConflictingEvidence, decidedAt);
        if (scanner)
            return new(RuleVersion, EngagementClass.SuspectedAutomation, ClassificationReason.ScannerPattern, decidedAt,
                AutomationKind.SecurityScanner);
        if (preview)
            return new(RuleVersion, EngagementClass.SuspectedAutomation, ClassificationReason.KnownPreview, decidedAt,
                AutomationKind.LinkPreview);
        if (crawler)
            return new(RuleVersion, EngagementClass.SuspectedAutomation, ClassificationReason.KnownCrawler, decidedAt,
                AutomationKind.OtherCrawler);
        if (human)
            return new(RuleVersion, EngagementClass.LikelyHuman, ClassificationReason.ForegroundActivation, decidedAt);
        return new(RuleVersion, EngagementClass.Unknown,
            ambiguous ? ClassificationReason.AmbiguousRequest : ClassificationReason.NoCorroboratingSignal, decidedAt);
    }
}
