using System.Security.Cryptography;
using System.Text.Json;
using TailorFolio.Contracts.Rendering;

namespace TailorFolio.RenderWorker.Rendering;

public sealed record RenderedPdf(byte[] Bytes, int PageCount);
public sealed record StagedPdf(string InputSha256, string PdfSha256, int Length, int? PageCount = null);

/// <summary>Stages a checked PDF under the broker's private job key. Concurrent successful attempts converge.</summary>
public sealed class PdfStage(string directory)
{
    public const int MaxPdfBytes = 32 * 1024 * 1024;
    private const string PdfName = "resume.pdf";
    private const string ManifestName = "manifest.json";
    private const UnixFileMode OwnerDirectory = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const UnixFileMode OwnerFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    public async Task<StagedPdf> SaveAsync(Guid job, ReadOnlyMemory<byte> package,
        Func<ReadOnlyMemory<byte>, CancellationToken, Task<RenderedPdf>> render, CancellationToken token)
    {
        if (job == Guid.Empty || !PdfRenderPackage.IsSupported(package))
            throw new InvalidDataException("Unsupported recipient bundle.");
        if (!Directory.Exists(directory) ||
            (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(directory) & ~OwnerDirectory) != 0))
            throw new IOException("A private staging directory is required.");

        token.ThrowIfCancellationRequested();
        var digest = Convert.ToHexString(SHA256.HashData(package.Span));
        var destination = Path.Combine(directory, job.ToString("N"));
        if (Directory.Exists(destination)) return await OpenAsync(destination, digest, token);

        var rendered = await render(package, token);
        var pdf = rendered.Bytes;
        if (rendered.PageCount < 1 || pdf.Length > MaxPdfBytes || !pdf.AsSpan().StartsWith("%PDF-"u8))
            throw new InvalidDataException("Invalid render output.");
        var manifest = new StagedPdf(digest, Convert.ToHexString(SHA256.HashData(pdf)), pdf.Length, rendered.PageCount);
        var attempt = Path.Combine(directory, "." + Guid.NewGuid().ToString("N"));
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(attempt);
        else Directory.CreateDirectory(attempt, OwnerDirectory);
        try
        {
            await WriteAsync(Path.Combine(attempt, PdfName), pdf, token);
            await WriteAsync(Path.Combine(attempt, ManifestName), JsonSerializer.SerializeToUtf8Bytes(manifest), token);
            token.ThrowIfCancellationRequested();
            try
            {
                Directory.Move(attempt, destination);
            }
            catch (IOException) when (Directory.Exists(destination))
            {
                return await OpenAsync(destination, digest, token);
            }
            return manifest;
        }
        finally
        {
            if (Directory.Exists(attempt)) Directory.Delete(attempt, recursive: true);
        }
    }

    private static async Task<StagedPdf> OpenAsync(string path, string digest, CancellationToken token)
    {
        await using var manifestFile = File.OpenRead(Path.Combine(path, ManifestName));
        var manifest = await JsonSerializer.DeserializeAsync<StagedPdf>(manifestFile, cancellationToken: token);
        if (manifest is null || manifest.InputSha256 != digest)
            throw new InvalidDataException("The job already has a different staged input.");

        await using var pdf = File.OpenRead(Path.Combine(path, PdfName));
        if (pdf.Length != manifest.Length || pdf.Length > MaxPdfBytes ||
            Convert.ToHexString(await SHA256.HashDataAsync(pdf, token)) != manifest.PdfSha256)
            throw new InvalidDataException("The staged bytes did not match their manifest.");
        return manifest;
    }

    private static async Task WriteAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken token)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Options = FileOptions.Asynchronous
        };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = OwnerFile;
        await using var file = new FileStream(path, options);
        await file.WriteAsync(bytes, token);
        await file.FlushAsync(token);
        file.Flush(flushToDisk: true);
    }
}
