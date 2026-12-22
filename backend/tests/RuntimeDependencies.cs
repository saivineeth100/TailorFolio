using System.Text.Json;

namespace TailorFolio;

internal static class RuntimeDependencies
{
    public static HashSet<string> Read(string project)
    {
        var manifest = typeof(RuntimeDependencies).Assembly.GetName().Name + ".deps.json";
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, manifest)));
        var root = document.RootElement;
        var target = root.GetProperty("runtimeTarget").GetProperty("name").GetString()!;
        var libraries = root.GetProperty("targets").GetProperty(target).EnumerateObject()
            .ToDictionary(library => library.Name.Split('/')[0], library => library.Value);

        // Start at the product assembly so test runner dependencies cannot satisfy or fail a guard.
        var reachable = new HashSet<string>();
        var pending = new Stack<string>();
        pending.Push(project);
        while (pending.TryPop(out var name))
        {
            if (!reachable.Add(name) || !libraries[name].TryGetProperty("dependencies", out var dependencies))
            {
                continue;
            }
            foreach (var dependency in dependencies.EnumerateObject())
            {
                pending.Push(dependency.Name);
            }
        }
        return reachable;
    }
}
