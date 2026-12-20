using TailorFolio.Domain.Catalog;

namespace TailorFolio.ResumeEngine.Catalog;

public static class BuiltIns
{
    public static ComponentKey Heading { get; } = new("heading", 1);

    public static bool CanRender(ComponentKey key) => key == Heading;
}
