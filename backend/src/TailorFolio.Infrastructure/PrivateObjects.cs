using System.Text.Json;
using TailorFolio.Application.Operations;

namespace TailorFolio.Infrastructure;

/// <summary>Private immutable version manifests. Only the activated database pointer selects an object.</summary>
public sealed class PrivateObjects(string directory)
{
    public async Task<Guid> StageAsync(Lease lease, CancellationToken token)
    {
        if (lease.Kind != Commands.Operation) throw new InvalidOperationException("Unsupported job.");
        var id = Guid.NewGuid();
        var path = Path.Combine(directory, $"{lease.Id:N}.{id:N}");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Options = FileOptions.Asynchronous };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        await using var stream = new FileStream(path, options);
        await JsonSerializer.SerializeAsync(stream, new { lease.Kind, lease.Id, lease.Version }, cancellationToken: token);
        await stream.FlushAsync(token);
        stream.Flush(flushToDisk: true);
        return id;
    }

    /// <summary>Only discard losing attempts after a terminal decision. Missing jobs stay private.</summary>
    public async Task SweepAsync(Func<Guid[], CancellationToken, Task<Dictionary<Guid, Guid?>>> finished,
        TimeProvider clock, CancellationToken token)
    {
        var marker = Path.Combine(directory, ".last-sweep");
        if (File.Exists(marker) && File.GetLastWriteTimeUtc(marker) > clock.GetUtcNow().UtcDateTime.AddHours(-1)) return;
        foreach (var batch in Directory.EnumerateFiles(directory, "*.*").Chunk(500))
        {
            token.ThrowIfCancellationRequested();
            var candidates = new List<(Guid Job, Guid Output, string Path)>();
            foreach (var path in batch)
            {
                if (Path.GetFileName(path).Split('.') is [var job, var output] &&
                    Guid.TryParseExact(job, "N", out var jobId) && Guid.TryParseExact(output, "N", out var result))
                    candidates.Add((jobId, result, path));
            }
            if (candidates.Count == 0) continue;
            var decisions = await finished(candidates.Select(c => c.Job).Distinct().ToArray(), token);
            foreach (var item in candidates)
            {
                if (decisions.TryGetValue(item.Job, out var active) && active != item.Output)
                    File.Delete(item.Path);
            }
        }
        await File.WriteAllTextAsync(marker, string.Empty, token);
    }
}
