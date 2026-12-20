using TailorFolio.Domain.Catalog;

namespace TailorFolio.Domain.UnitTests.Catalog;

public sealed class ComponentKeyTests
{
    [Fact]
    public void IdentityIncludesTheVersion()
    {
        Assert.Equal(new ComponentKey("heading", 1), new ComponentKey("heading", 1));
        Assert.NotEqual(new ComponentKey("heading", 1), new ComponentKey("heading", 2));
    }

    [Fact]
    public void InvalidKeysCannotBeConstructed()
    {
        Assert.Throws<ArgumentException>(() => new ComponentKey(" ", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ComponentKey("heading", 0));
    }
}
