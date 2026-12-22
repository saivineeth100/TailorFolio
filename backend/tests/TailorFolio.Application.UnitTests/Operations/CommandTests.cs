using TailorFolio.Application.Operations;

namespace TailorFolio.Application.UnitTests.Operations;

public sealed class CommandTests
{
    [Fact]
    public void OrderedBatchAdvancesOnceAndIncludesTargetInFingerprint()
    {
        var target = Guid.NewGuid();
        var commands = Commands.Normalize(new(Guid.NewGuid(), 0,
            [new("paper", "letter"), new("orientation", " LANDSCAPE "), new("paper", "a4")]));
        Assert.Equal(new Settings(1, "a4", "landscape"), commands.Apply(Settings.Initial));
        Assert.NotEqual(commands.Fingerprint(target, 0), commands.Fingerprint(Guid.NewGuid(), 0));
        Assert.NotEqual(commands.Fingerprint(target, 0), commands.Fingerprint(target, 1));
    }

    [Fact]
    public void NullOrEmptyCommandsRejectWholeBatch()
    {
        Assert.Null(Commands.Normalize(new(Guid.NewGuid(), 0, [])).Apply(Settings.Initial));
        Assert.Null(Commands.Normalize(new(Guid.NewGuid(), 0, [new("paper", "letter"), null])).Apply(Settings.Initial));
    }
}
