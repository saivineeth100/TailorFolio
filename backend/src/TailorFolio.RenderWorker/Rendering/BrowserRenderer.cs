using System.Buffers.Binary;
using System.Diagnostics;

namespace TailorFolio.RenderWorker.Rendering;

internal sealed class BrowserRenderer(string node, string script, string assets)
{
    internal async Task<RenderedPdf> RenderAsync(ReadOnlyMemory<byte> package, CancellationToken token)
    {
        var scratch = Directory.CreateTempSubdirectory("tailorfolio-print-");
        try
        {
            var start = new ProcessStartInfo(node)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = scratch.FullName
            };
            start.Environment.Clear();
            start.Environment["HOME"] = scratch.FullName;
            start.Environment["TMPDIR"] = scratch.FullName;
            start.Environment["PATH"] = "/usr/bin:/bin";
            start.Environment["LC_ALL"] = "C.UTF-8";
            start.ArgumentList.Add(script);
            start.ArgumentList.Add(assets);
            start.ArgumentList.Add("--page-count-prefix");
            using var process = Process.Start(start) ?? throw new IOException("Unable to start renderer.");
            try
            {
                using var registration = token.Register(() => Stop(process));
                var input = SendAsync(process, package, token);
                var output = ReadAsync(process, token);
                var diagnostics = process.StandardError.BaseStream.CopyToAsync(Stream.Null, token);
                await Task.WhenAll(process.WaitForExitAsync(token), input, output, diagnostics);
                if (process.ExitCode != 0) throw new InvalidDataException("PDF rendering failed.");
                return await output;
            }
            finally
            {
                Stop(process);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        }
        finally
        {
            scratch.Delete(recursive: true);
        }
    }

    private static async Task SendAsync(Process process, ReadOnlyMemory<byte> package, CancellationToken token)
    {
        await using var input = process.StandardInput.BaseStream;
        await input.WriteAsync(package, token);
    }

    private static async Task<RenderedPdf> ReadAsync(Process process, CancellationToken token)
    {
        var stream = process.StandardOutput.BaseStream;
        var countBytes = new byte[sizeof(int)];
        await stream.ReadExactlyAsync(countBytes, token);
        var pageCount = BinaryPrimitives.ReadInt32BigEndian(countBytes);
        using var output = new MemoryStream();
        var buffer = new byte[81920];
        while (await stream.ReadAsync(buffer, token) is var count && count > 0)
        {
            if (output.Length + count > PdfStage.MaxPdfBytes)
            {
                Stop(process);
                throw new InvalidDataException("PDF exceeded the output limit.");
            }
            output.Write(buffer, 0, count);
        }
        return new(output.ToArray(), pageCount);
    }

    private static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The child can exit between the check and the signal.
        }
    }
}
