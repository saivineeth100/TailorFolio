using System.Reflection;
using ModelContextProtocol.Server;
using TailorFolio.Mcp.Tools;

namespace TailorFolio.Mcp.UnitTests.Tools;

public sealed class CatalogToolsTests
{
    [Fact]
    public void CatalogHasStableReadOnlyStructuredToolMetadata()
    {
        var attribute = typeof(CatalogTools).GetMethod(nameof(CatalogTools.ListAsync))!
            .GetCustomAttribute<McpServerToolAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal("list_components", attribute.Name);
        Assert.True(attribute.ReadOnly);
        Assert.True(attribute.UseStructuredContent);
    }
}
