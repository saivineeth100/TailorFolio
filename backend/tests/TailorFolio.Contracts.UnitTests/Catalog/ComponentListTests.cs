using System.Text.Json;
using TailorFolio.Contracts.Catalog;

namespace TailorFolio.Contracts.UnitTests.Catalog;

public sealed class ComponentListTests
{
    [Fact]
    public void ResponseIncludesOnlyPublicComponentMetadata()
    {
        var list = new ComponentList([new ComponentVersion("heading", 1)]);
        var json = JsonSerializer.Serialize(list, JsonSerializerOptions.Web);
        Assert.Equal("""{"items":[{"id":"heading","version":1,"origin":"built-in"}]}""", json);
    }
}
