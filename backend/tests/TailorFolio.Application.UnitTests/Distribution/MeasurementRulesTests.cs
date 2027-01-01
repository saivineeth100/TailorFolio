using TailorFolio.Application.Distribution;

namespace TailorFolio.Application.UnitTests.Distribution;

public sealed class MeasurementRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 0, 0, 0, TimeSpan.Zero);
    private static readonly MeasurementPolicy Policy = new(3, 30, 90, true);
    private static readonly MeasurementState State = new(MeasurementSignals.All, 3, 1, MeasurementStatus.Requested, null);
    private static readonly MeasurementContext Context = new(Guid.NewGuid(), Guid.NewGuid(), 3, 1, MeasurementSurface.Web,
        MeasurementSignals.WebActivity, true, true, true, false, Now);

    [Fact]
    public void BoundsDetailAndAggregateRetentionByTheirPolicyAndShareExpiry()
    {
        Assert.Equal(new MeasurementRetention(Now.AddDays(30), Now.AddDays(90)),
            MeasurementRules.Evaluate(Policy, State, Now.AddDays(100), Context, Now));
        Assert.Equal(new MeasurementRetention(Now.AddDays(10), Now.AddDays(10)),
            MeasurementRules.Evaluate(Policy, State, Now.AddDays(10), Context, Now));
        Assert.Equal(new MeasurementRetention(Now.AddDays(30), Now.AddDays(45)),
            MeasurementRules.Evaluate(Policy, State, Now.AddDays(45), Context, Now));
    }

    [Fact]
    public void AutomaticMeasurementRequiresAnExplicitMatchingPolicyAndStillChecksNoticeAndSignals()
    {
        var expires = Now.AddDays(10);
        var navigation = Context with { ChoiceSatisfied = false };
        var policy = Policy with { AutomaticPolicyVersion = 3, WebPixelEnabled = true };
        Assert.False(policy.PixelAvailable);
        Assert.NotNull(MeasurementRules.Evaluate(policy, State, expires, navigation, Now));
        Assert.Null(MeasurementRules.Evaluate(policy with { AutomaticPolicyVersion = 2 }, State, expires, navigation, Now));
        Assert.Null(MeasurementRules.Evaluate(policy, State, expires, navigation with { NoticeSatisfied = false }, Now));
        Assert.Null(MeasurementRules.Evaluate(policy, State, expires, navigation with { SignalVerified = false }, Now));
        Assert.Null(MeasurementRules.Evaluate(policy, State with { Status = MeasurementStatus.Disabled }, expires, navigation, Now));
    }

    [Fact]
    public void RejectsMissingConsentStaleVersionsAndUnverifiedDelivery()
    {
        var expires = Now.AddDays(10);
        MeasurementContext[] denied =
        [
            Context with { NoticeSatisfied = false },
            Context with { ChoiceSatisfied = false },
            Context with { SignalVerified = false },
            Context with { IsPreview = true },
            Context with { PolicyVersion = 2 },
            Context with { CollectionVersion = 2 },
            Context with { Surface = MeasurementSurface.DownloadedPdf },
            Context with { Signal = MeasurementSignals.DownloadRequests },
            Context with { Signal = MeasurementSignals.LinkRequests },
            Context with { Signal = MeasurementSignals.All },
            Context with { ObservedAt = Now.AddDays(-30) },
            Context with { ObservedAt = Now.AddSeconds(1) }
        ];
        Assert.All(denied, candidate => Assert.Null(MeasurementRules.Evaluate(Policy, State, expires, candidate, Now)));
        Assert.Null(MeasurementRules.Evaluate(Policy, State, Now, Context, Now));
        Assert.Null(MeasurementRules.Evaluate(Policy with { RetentionAvailable = false }, State, expires, Context, Now));
        Assert.Null(MeasurementRules.Evaluate(Policy with { AggregateDays = 10 }, State, expires, Context, Now));
        Assert.Null(MeasurementRules.Evaluate(Policy with { Version = 4 }, State, expires, Context, Now));
        Assert.Null(MeasurementRules.Evaluate(Policy, State with { Requested = MeasurementSignals.LinkRequests }, expires, Context, Now));
        Assert.Null(MeasurementRules.Evaluate(Policy, State with { Status = MeasurementStatus.Disabled }, expires, Context, Now));
    }
}
