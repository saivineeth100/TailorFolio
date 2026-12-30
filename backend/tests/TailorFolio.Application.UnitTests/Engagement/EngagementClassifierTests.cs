using TailorFolio.Application.Engagement;

namespace TailorFolio.Application.UnitTests.Engagement;

public sealed class EngagementClassifierTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 4, 0, TimeSpan.FromHours(2));

    [Theory]
    [InlineData(EngagementEvidence.None, EngagementClass.Unknown, ClassificationReason.NoCorroboratingSignal)]
    [InlineData(EngagementEvidence.CrossOccurrenceBurst, EngagementClass.Unknown, ClassificationReason.NoCorroboratingSignal)]
    [InlineData(EngagementEvidence.ScannerIndicator, EngagementClass.Unknown, ClassificationReason.NoCorroboratingSignal)]
    [InlineData(EngagementEvidence.AmbiguousRequest, EngagementClass.Unknown, ClassificationReason.AmbiguousRequest)]
    [InlineData(EngagementEvidence.KnownPreview | EngagementEvidence.CorrelatedForegroundActivation,
        EngagementClass.Unknown, ClassificationReason.ConflictingEvidence)]
    [InlineData(EngagementEvidence.ScannerIndicator | EngagementEvidence.CorrelatedForegroundActivation,
        EngagementClass.Unknown, ClassificationReason.ConflictingEvidence)]
    [InlineData(EngagementEvidence.CorrelatedForegroundActivation,
        EngagementClass.LikelyHuman, ClassificationReason.ForegroundActivation)]
    [InlineData(EngagementEvidence.KnownPreview, EngagementClass.SuspectedAutomation,
        ClassificationReason.KnownPreview, AutomationKind.LinkPreview)]
    [InlineData(EngagementEvidence.ScannerIndicator | EngagementEvidence.CrossOccurrenceBurst, EngagementClass.SuspectedAutomation,
        ClassificationReason.ScannerPattern, AutomationKind.SecurityScanner)]
    [InlineData(EngagementEvidence.KnownCrawler, EngagementClass.SuspectedAutomation,
        ClassificationReason.KnownCrawler, AutomationKind.OtherCrawler)]
    public void KeepsEvidenceDecisionsVersioned(EngagementEvidence evidence, EngagementClass classification,
        ClassificationReason reason, AutomationKind? automation = null)
    {
        var decision = EngagementClassifier.Decide(evidence, Now, surfaceValidated: true);
        Assert.Equal(new ClassificationDecision("rules-1", classification, reason, Now.ToUniversalTime(), automation), decision);
        Assert.Equal(TimeSpan.Zero, decision.DecidedAt.Offset);
    }

    [Fact]
    public void LeavesUnvalidatedTrafficUnknownAndExcludesInternalActivity()
    {
        var decision = EngagementClassifier.Decide(EngagementEvidence.CorrelatedForegroundActivation, Now);
        Assert.Equal(EngagementClass.Unknown, decision.Classification);
        Assert.Equal(ClassificationReason.SurfaceUnvalidated, decision.Reason);
        var internalActivity = EngagementClassifier.Decide(EngagementEvidence.Internal | EngagementEvidence.KnownPreview, Now);
        Assert.Equal(EngagementClass.Excluded, internalActivity.Classification);
    }
}
