using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using TailorFolio.Application.Distribution;

namespace TailorFolio.Infrastructure;

/// <summary>Calls the isolated render worker and serves only broker-selected private object keys.</summary>
public sealed class StagedSharePdfFiles(string? executable, string? worker, string? stage, string? node,
    string? script, string? assets) : ISharePdfFiles
{
    private static readonly TimeSpan WorkerTimeout = TimeSpan.FromSeconds(75);
    private const long MaxPdfBytes = 32 * 1024 * 1024;
    private readonly SemaphoreSlim renderSlot = new(1);

    public async Task<bool> StageAsync(Guid job, string bundle, CancellationToken token)
    {
        if (new[] { executable, worker, stage, node, script, assets }
            .Any(path => path is null || !Path.IsPathFullyQualified(path)))
            return false;

        if (!await renderSlot.WaitAsync(0, token)) return false;
        try
        {
            return await RenderAsync(job, bundle, token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception error) when (error is IOException or Win32Exception or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            renderSlot.Release();
        }
    }

    private async Task<bool> RenderAsync(Guid job, string bundle, CancellationToken token)
    {
        var start = new ProcessStartInfo(executable!)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = stage!
        };
        start.Environment.Clear();
        start.Environment["PATH"] = "/usr/bin:/bin";
        start.Environment["LC_ALL"] = "C.UTF-8";
        foreach (var arg in new[] { worker!, job.ToString("D"), stage!, node!, script!, assets! })
            start.ArgumentList.Add(arg);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(WorkerTimeout);
        using var process = Process.Start(start) ?? throw new IOException("Could not start the PDF worker.");
        using var stopOnTimeout = timeout.Token.Register(() => Stop(process));
        try
        {
            await Task.WhenAll(process.WaitForExitAsync(timeout.Token),
                WriteBundleAsync(process, bundle, timeout.Token),
                process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, timeout.Token),
                process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token));
            if (process.ExitCode != 0) return false;
            await using var file = Open(job);
            return file is not null;
        }
        finally
        {
            Stop(process);
            await process.WaitForExitAsync(CancellationToken.None);
        }
    }

    private static async Task WriteBundleAsync(Process process, string bundle, CancellationToken token)
    {
        await using var input = process.StandardInput;
        await input.WriteAsync(bundle.AsMemory(), token);
    }

    private static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The worker can exit between the check and the signal.
        }
    }

    public async Task<int?> ReadPageCountAsync(Guid job, CancellationToken token)
    {
        if (stage is null || !Path.IsPathFullyQualified(stage)) return null;
        try
        {
            await using var pdf = Open(job);
            if (pdf is null) return null;
            await using var manifest = File.OpenRead(Path.Combine(stage, job.ToString("N"), "manifest.json"));
            if (manifest.Length > 1024) return null;
            using var metadata = await JsonDocument.ParseAsync(manifest, cancellationToken: token);
            var root = metadata.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("Length", out var length) && length.ValueKind == JsonValueKind.Number &&
                length.TryGetInt64(out var bytes) && bytes == pdf.Length &&
                root.TryGetProperty("PageCount", out var count) && count.ValueKind == JsonValueKind.Number &&
                count.TryGetInt32(out var pages) && pages > 0 ? pages : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public Stream? Open(Guid job)
    {
        if (stage is null || !Path.IsPathFullyQualified(stage)) return null;
        try
        {
            var file = new FileStream(Path.Combine(stage, job.ToString("N"), "resume.pdf"),
                FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
            if (file.Length is > 0 and <= MaxPdfBytes) return file;
            file.Dispose();
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
