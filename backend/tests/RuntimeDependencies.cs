using System.Text.Json;

namespace TailorFolio;

internal static class RuntimeDependencies
{
    public static HashSet<string> Read()
    {
        var manifest = typeof(RuntimeDependencies).Assembly.GetName().Name + ".deps.json";
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, manifest)));
        return document.RootElement.GetProperty("libraries").EnumerateObject()
            .Select(library => library.Name.Split('/')[0]).ToHashSet();
    }
}
