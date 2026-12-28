using System.Security.Cryptography;
using System.Text.Json;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Operations;

public sealed record PrintDefaults(Guid WorkspaceId, long Version, string Paper, string Orientation);
public sealed record OperationReceipt(Guid WorkspaceId, Guid Id, string Actor, string Client, string Operation,
    Guid Key, string Fingerprint, long Version, DateTimeOffset At)
{
    public Guid? ResultId { get; init; }
    public Guid? GrantId { get; init; }
    public int? GrantVersion { get; init; }

    internal static string FingerprintFor<T>(T request) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
}

public sealed record AuditEvent(Guid WorkspaceId, Guid Id, string Actor, string Operation, long Version, DateTimeOffset At);
public sealed record OutboxEvent(Guid WorkspaceId, Guid Id, string Kind, long Version, int PolicyVersion, DateTimeOffset At);
public sealed record WorkItem(Guid WorkspaceId, Guid Id, string Kind, string State, int Attempt,
    DateTimeOffset Available, string? Worker, Guid? LeaseToken, DateTimeOffset? Expires, Guid? Result);

internal sealed record ScheduledJob(string Actor, Guid Workspace, string Client, DateTimeOffset At, string State, DateTimeOffset? Due);
internal sealed record FinishedJob(Guid Id, Guid? Result);

internal static class OperationRows
{
    internal static Task<OperationReceipt?> FindReceiptAsync(this AccountContext db, Owner owner,
        string operation, Guid key, CancellationToken token) =>
        db.Receipts.AsNoTracking().SingleOrDefaultAsync(row => row.WorkspaceId == owner.Workspace &&
            row.Actor == owner.Actor && row.Client == owner.Client && row.Operation == operation && row.Key == key, token);

    internal static void ConfigureOperations(this ModelBuilder builder)
    {
        builder.Entity<PrintDefaults>().HasKey(x => x.WorkspaceId);
        builder.Entity<PrintDefaults>().HasOne<Workspace>().WithOne().HasForeignKey<PrintDefaults>(x => x.WorkspaceId);
        builder.Entity<OperationReceipt>().ToTable(table => table.HasCheckConstraint("receipt_grant_pair", """
            ("GrantId" IS NULL) = ("GrantVersion" IS NULL)
            AND ("GrantId" IS NULL OR ("GrantVersion" > 0 AND "ResultId" IS NOT NULL))
            """));
        builder.Entity<OperationReceipt>().HasKey(x => new { x.WorkspaceId, x.Id });
        builder.Entity<OperationReceipt>().HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId);
        builder.Entity<OperationReceipt>().HasIndex(x => new { x.WorkspaceId, x.Actor, x.Client, x.Operation, x.Key }).IsUnique();
        builder.Entity<AuditEvent>().HasKey(x => new { x.WorkspaceId, x.Id });
        builder.Entity<AuditEvent>().HasOne<OperationReceipt>().WithMany().HasForeignKey(x => new { x.WorkspaceId, x.Id });
        builder.Entity<OutboxEvent>().HasKey(x => new { x.WorkspaceId, x.Id, x.Kind });
        builder.Entity<OutboxEvent>().HasOne<OperationReceipt>().WithMany().HasForeignKey(x => new { x.WorkspaceId, x.Id });
        builder.Entity<WorkItem>().HasKey(x => new { x.WorkspaceId, x.Id, x.Kind });
        builder.Entity<WorkItem>().HasOne<OutboxEvent>().WithMany().HasForeignKey(x => new { x.WorkspaceId, x.Id, x.Kind });
        builder.Entity<WorkItem>().HasIndex(x => new { x.WorkspaceId, x.State, x.Available });

        builder.Entity<ScheduledJob>().HasNoKey().ToView("worker_schedule", "public");
        builder.Entity<FinishedJob>().HasNoKey().ToView("worker_finished", "public");
    }
}
