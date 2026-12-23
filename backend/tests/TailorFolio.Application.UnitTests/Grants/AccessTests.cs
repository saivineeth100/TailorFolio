using TailorFolio.Application.Grants;

namespace TailorFolio.Application.UnitTests.Grants;

public sealed class AccessTests
{
    [Fact]
    public void ExactActionsAndFieldsAreIndependentEvenWithSharedScopes()
    {
        var record = Guid.NewGuid();
        var permission = new Permission("update_profile_record", record, "summary", Guid.NewGuid(), new string('A', 64));
        var access = new Access([permission], ["profile.write"]);
        Assert.True(access.Allows(new(permission)));
        Assert.False(access.Allows(new(permission with { Action = "create_profile_record" })));
        Assert.False(access.Allows(new(permission with { Field = "notes" })));
        Assert.False(access.Allows(new(permission with { Resource = Guid.NewGuid() })));
        Assert.False(access.Allows(new(permission with { Digest = new string('B', 64) })));
        Assert.False(new Access([permission], ["drafts.read"]).Allows(new(permission)));
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("unlock")]
    [InlineData("edit_final")]
    [InlineData("set_preferences")]
    [InlineData("unknown")]
    public void OwnerDecisionsCannotBeGranted(string action) =>
        Assert.False(new Permission(action, Guid.NewGuid(), "summary").Valid());

    [Fact]
    public void FilterAndBatchRejectLockedCommandsBeforeDispatch()
    {
        var edit = new Permission("edit_resume", Guid.NewGuid(), "position");
        var access = new Access([edit], ["drafts.arrange"]);
        Command[] commands = [new(edit), new(edit, Locked: true)];
        Assert.Single(commands, command => access.Allows(command));
        Assert.False(access.AllowsBatch(commands));
        Assert.False(access.AllowsBatch([]));
        Assert.False(access.AllowsBatch([new(edit), new(edit with { Action = "unlock" })]));
    }
}
