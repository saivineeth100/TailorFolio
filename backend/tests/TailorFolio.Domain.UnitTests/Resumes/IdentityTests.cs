using TailorFolio.Domain.Resumes;

namespace TailorFolio.Domain.UnitTests.Resumes;

public sealed class IdentityTests
{
    private static readonly DraftId Draft = new("workspace-a", "F1");

    [Fact]
    public void IdentitiesIncludeWorkspaceDraftAndPlacementScopes()
    {
        var other = new DraftId("workspace-a", "F2");
        Assert.NotEqual(Draft, new DraftId("workspace-b", "F1"));
        Assert.NotEqual(new DraftItemId(Draft, "P1"), new DraftItemId(other, "P1"));
        Assert.NotEqual(new NodeId(Draft, "p-main"), new NodeId(other, "p-main"));
        Assert.Equal(new NodeId(Draft, "p-main"), new NodeId(Draft, "p-main"));

        var main = new PlacementId(Draft, "project-main");
        var highlight = new PlacementId(Draft, "project-highlight");
        Assert.NotEqual(main, new PlacementId(other, "project-main"));
        Assert.NotEqual(new LinkSlotId(main, "demo"), new LinkSlotId(highlight, "demo"));
        Assert.NotEqual(new LinkSlotId(main, "demo"), new LinkSlotId(main, "repository"));
        Assert.Equal(new LinkSlotId(main, "demo"), new LinkSlotId(main, "demo"));
    }

    [Fact]
    public void IdentitiesRejectMissingComponentsAndInvalidVersions()
    {
        Assert.Throws<ArgumentException>(() => new DraftId(" ", "F1"));
        Assert.Throws<ArgumentException>(() => new MasterRecordId("workspace-a", ""));
        Assert.Throws<ArgumentException>(() => new FieldKey(" "));
        Assert.Throws<ArgumentException>(() => new DraftItemId(Draft, ""));
        Assert.Throws<ArgumentException>(() => new NodeId(Draft, " "));
        Assert.Throws<ArgumentException>(() => new PlacementId(Draft, ""));
        Assert.Throws<ArgumentException>(() => new LinkSlotId(new PlacementId(Draft, "main"), ""));
        var source = new MasterFieldId(new MasterRecordId("workspace-a", "P1"), new FieldKey("overview"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SourceVersion(source, 0));
        Assert.NotEqual(new SourceVersion(source, 3), new SourceVersion(source, 4));
    }

    [Fact]
    public void BindingCannotAttachAnotherWorkspacesRecord()
    {
        var target = new DraftFieldId(new DraftItemId(Draft, "about"), new FieldKey("summary"));
        Assert.Throws<ArgumentException>(() => new FieldBinding(target, new MasterRecordId("workspace-b", "profile"), 4));
    }
}
