using TailorFolio.Domain.Catalog;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.ResumeEngine.UnitTests.Catalog;

public sealed class BuiltInsTests
{
    [Theory]
    [InlineData("heading", 1, true)]
    [InlineData("heading", 2, false)]
    [InlineData("script", 1, false)]
    public void RequiresExactRegistration(string id, int version, bool supported) =>
        Assert.Equal(supported, BuiltIns.CanRender(new ComponentKey(id, version)));
}
