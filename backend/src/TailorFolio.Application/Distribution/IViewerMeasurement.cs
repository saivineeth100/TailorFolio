namespace TailorFolio.Application.Distribution;

public sealed record ViewerMeasurementScope(Guid Distribution, Guid Revision, Guid PdfJob, int PolicyVersion,
    int CollectionVersion, DateTimeOffset ExpiresAt);

public sealed record ViewerMeasurementSession(ViewerMeasurementScope Scope, Guid Session, DateTimeOffset ExpiresAt,
    bool PageVisibilityAllowed = false);

/// <summary>Opens consent scopes and records raw starts for active hosted PDF viewers.</summary>
public interface IViewerMeasurement
{
    Task<ViewerMeasurementScope?> ReadViewerScopeAsync(string reference, CancellationToken token);
    Task<bool> RecordPageAsync(string reference, ViewerMeasurementSession session, int page, CancellationToken token);
    Task<bool> RecordViewerAsync(string reference, ViewerMeasurementSession session, CancellationToken token);
}
