using System.Security.Cryptography;
using System.Text.Json;

namespace TailorFolio.Application.Operations;

/// <summary>Actor and client come from the authenticated adapter. The target still requires authorization.</summary>
public sealed record Owner(string Actor, Guid Workspace, string Client);
public sealed record Change(string? Field, string? Value);
public sealed record Batch(Guid Key, long? ExpectedVersion, Change?[]? Changes);
public sealed record Receipt(Guid Id, Guid Workspace, long Version);
public sealed record Outcome(Receipt? Result, string? Error);
public sealed record Settings(long Version, string Paper, string Orientation)
{
    public static Settings Initial => new(0, "a4", "portrait");
}

public interface IOperations
{
    Task<Outcome> ExecuteAsync(Owner owner, Batch batch, CancellationToken token);
    Task<Receipt?> RecoverAsync(string actor, string client, Guid id, CancellationToken token);
    Task<Settings?> ReadAsync(Owner owner, CancellationToken token);
}

public sealed record Commands(Change[] Changes)
{
    public const string Operation = "print-defaults";
    private const int MaxChanges = 32;

    public static Commands Normalize(Batch batch) => new(batch.Changes?.Select(change =>
        new Change(change?.Field?.Trim().ToLowerInvariant(), change?.Value?.Trim().ToLowerInvariant())).ToArray() ?? []);

    public string Fingerprint(Guid workspace, long? version) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { workspace, version, Changes })));

    public Settings? Apply(Settings current)
    {
        if (Changes.Length is 0 or > MaxChanges) return null;
        foreach (var change in Changes)
        {
            switch (change)
            {
                case { Field: "paper", Value: "a4" or "letter" }:
                    current = current with { Paper = change.Value };
                    break;
                case { Field: "orientation", Value: "portrait" or "landscape" }:
                    current = current with { Orientation = change.Value };
                    break;
                default:
                    return null;
            }
        }
        return current with { Version = checked(current.Version + 1) };
    }
}
