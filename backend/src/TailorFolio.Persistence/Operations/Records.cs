namespace TailorFolio.Persistence.Operations;

public sealed record PrintDefaults(Guid WorkspaceId, long Version, string Paper, string Orientation);
public sealed record OperationReceipt(Guid WorkspaceId, Guid Id, string Actor, string Client, string Operation,
    Guid Key, string Fingerprint, long Version, DateTimeOffset At)
{
    public Guid? ResultId { get; init; }
    public Guid? GrantId { get; init; }
    public int? GrantVersion { get; init; }
}
public sealed record AuditEvent(Guid WorkspaceId, Guid Id, string Actor, string Operation, long Version, DateTimeOffset At);
public sealed record OutboxEvent(Guid WorkspaceId, Guid Id, string Kind, long Version, int PolicyVersion, DateTimeOffset At);
public sealed record WorkItem(Guid WorkspaceId, Guid Id, string Kind, string State, int Attempt,
    DateTimeOffset Available, string? Worker, Guid? LeaseToken, DateTimeOffset? Expires, Guid? Result);
