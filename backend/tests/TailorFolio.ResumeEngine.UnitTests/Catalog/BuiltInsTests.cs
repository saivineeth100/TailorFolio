using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.ResumeEngine.UnitTests.Catalog;

public sealed class BuiltInsTests
{
    [Theory]
    [InlineData("bullet-list", 1, true)]
    [InlineData("contact-item", 1, true)]
    [InlineData("date-range", 1, true)]
    [InlineData("heading", 1, true)]
    [InlineData("link", 1, true)]
    [InlineData("spacer", 1, true)]
    [InlineData("text", 1, true)]
    [InlineData("heading", 2, false)]
    [InlineData("project-record", 2, true)]
    [InlineData("project-record", 3, false)]
    [InlineData("script", 1, false)]
    public void RequiresExactRegistration(string id, int version, bool supported) =>
        Assert.Equal(supported, BuiltIns.CanRender(new ComponentKey(id, version)));

    [Fact]
    public void RegistersEveryProfileKindWithoutTreatingRecordsAsPrimitiveSlots()
    {
        var kinds = Enum.GetValues<RecordKind>();
        Assert.Equal(kinds.Length, RecordComponents.Keys.Count);
        foreach (var kind in kinds)
        {
            var key = new ComponentKey(kind.ToString().ToLowerInvariant() + "-record", 1);
            Assert.Equal(kind, RecordComponents.FindKind(key));
            Assert.True(BuiltIns.CanRender(key));
            Assert.Null(BuiltIns.FindSlots(key));
        }
    }
}
