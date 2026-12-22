using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Resumes;

namespace TailorFolio.ResumeEngine.UnitTests.Resumes;

public sealed class BoundFieldTests
{
    private const string Workspace = "workspace-a";
    private static readonly DraftId F1 = new(Workspace, "F1");
    private static readonly DraftId F2 = new(Workspace, "F2");

    [Fact]
    public void EditingCopiedHiddenFieldPreservesTheOriginalAndAcceptedSource()
    {
        var original = Replace(Create(F1, "C1", "description", 2), "Coursework") with { Hidden = true };
        var target = new DraftItemId(F2, "certificate-copy");
        var copy = original.CopyTo(target);
        var revised = Replace(copy, "Cloud coursework");

        Assert.Equal(target, revised.Binding.Target.Item);
        Assert.Equal(Source("C1", "description", 2), revised.Binding.Source);
        Assert.True(revised.Hidden);
        Assert.Equal("Coursework", original.Replacement);
        Assert.Equal("Coursework", copy.Replacement);
        Assert.Equal(F1, original.Binding.Target.Item.Draft);
    }

    [Fact]
    public void SummaryRequiresOneExactAcceptedSource()
    {
        var summary = Replace(Create(F1, "profile", "summary", 4), "Builds tools");
        var source = summary.Binding.Source;
        AssertRejected(summary, []);
        AssertRejected(summary, [Source("A1", "text", 1), Source("P1", "overview", 3)]);
        AssertRejected(summary, [source, source]);
        AssertRejected(summary, [Source("profile", "headline", 4)]);
        AssertRejected(summary, [Source("education", "summary", 4)]);
        AssertRejected(summary, [Source("profile", "summary", 5)]);
        AssertRejected(summary, [Source("profile", "summary", 4, "workspace-b")]);
        AssertRejected(summary, [source], " ");
        Assert.Equal(source, summary.Binding.Source);
        Assert.Equal("Builds tools", summary.Replacement);
    }

    [Fact]
    public void ReplacingOneSummaryLeavesTheSiblingAndItsLockIntact()
    {
        var first = Replace(Create(F1, "profile", "summary", 4), "Builds tools") with { Locked = true };
        var second = Replace(Create(F2, "profile", "summary", 4), "Designs dashboards");
        AssertRejected(first, [first.Binding.Source]);
        var revised = Replace(second, "Builds dashboards");
        Assert.Equal(first.Binding.Source, revised.Binding.Source);
        Assert.Equal("Builds tools", first.Replacement);
        Assert.True(first.Locked);
        Assert.Equal("Designs dashboards", second.Replacement);
        Assert.False(revised.Locked);
    }

    [Fact]
    public void ProjectCannotUseCertificateDescription()
    {
        var project = Create(F1, "P1", "overview", 3);
        AssertRejected(project, [Source("C1", "description", 2)]);
    }

    [Fact]
    public void CopyKeepsDirectMasterReferenceAndPrivateEdits()
    {
        var original = Replace(Create(F1, "profile", "summary", 4), "Builds tools") with { Locked = true };
        var item = new DraftItemId(new DraftId(Workspace, "F3"), "about-copy");
        var copy = original.CopyTo(item);
        Assert.Equal(item, copy.Binding.Target.Item);
        Assert.Equal(Source("profile", "summary", 4), copy.Binding.Source);
        Assert.True(copy.Locked);
        Assert.Equal(original.Replacement, copy.Replacement);
        Assert.Throws<ArgumentException>(() => original.CopyTo(new DraftItemId(new DraftId("workspace-b", "F3"), "about")));
        Assert.Throws<ArgumentException>(() => original.CopyTo(original.Binding.Target.Item));
    }

    [Fact]
    public void ExplicitLocalTextIsIndependentOfMasterBindings()
    {
        var target = new DraftFieldId(new DraftItemId(F1, "local"), new FieldKey("summary"));
        var local = new ResumeOnlyField(target, "Original");
        Assert.Equal(target, local.Target);
        Assert.Equal("Original", local.Text);
        Assert.Throws<ArgumentException>(() => new ResumeOnlyField(target, " "));
        Assert.DoesNotContain(local.Text, local.ToString());
        var bound = Replace(Create(F1, "profile", "summary", 4), "Private wording");
        Assert.DoesNotContain("Private wording", bound.ToString());
    }

    private static BoundField Create(DraftId draft, string record, string key, int version)
    {
        var target = new DraftFieldId(new DraftItemId(draft, record + "-item"), new FieldKey(key));
        return new BoundField(new FieldBinding(target, new MasterRecordId(Workspace, record), version));
    }

    private static SourceVersion Source(string record, string key, int version, string workspace = Workspace) =>
        new(new MasterFieldId(new MasterRecordId(workspace, record), new FieldKey(key)), version);

    private static BoundField Replace(BoundField field, string text)
    {
        Assert.True(field.TryReplace([field.Binding.Source], text, out var result));
        Assert.Equal(field.Binding, result.Binding);
        Assert.Equal(text, result.Replacement);
        return result;
    }

    private static void AssertRejected(BoundField original, SourceVersion[] sources, string text = "Rejected")
    {
        Assert.False(original.TryReplace(sources, text, out var result));
        Assert.Same(original, result);
    }
}
