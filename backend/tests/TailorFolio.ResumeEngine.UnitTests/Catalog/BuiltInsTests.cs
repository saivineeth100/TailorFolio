using TailorFolio.Domain.Catalog;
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
    [InlineData("script", 1, false)]
    public void RequiresExactRegistration(string id, int version, bool supported) =>
        Assert.Equal(supported, BuiltIns.CanRender(new ComponentKey(id, version)));
}
