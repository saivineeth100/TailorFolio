using System.Text.Json;

namespace TailorFolio.Contracts.Rendering;

/// <summary>The frozen recipient bundle. Worker input has no title, owner identity or restoration envelope.</summary>
public static class PdfRenderPackage
{
    public const int MaxBytes = 4 * 1024 * 1024;

    /// <summary>Checks the version and allowlisted envelope before a renderer can receive it.</summary>
    public static bool IsSupported(ReadOnlyMemory<byte> bytes)
    {
        if (bytes.IsEmpty || bytes.Length > MaxBytes) return false;
        try
        {
            using var json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 128 });
            var root = json.RootElement;
            return root.ValueKind == JsonValueKind.Object && root.EnumerateObject().Count() == 2 &&
                root.TryGetProperty("formatVersion", out var version) && version.ValueKind == JsonValueKind.Number &&
                version.TryGetInt32(out var number) && number == 1 &&
                root.TryGetProperty("document", out var document) && document.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
