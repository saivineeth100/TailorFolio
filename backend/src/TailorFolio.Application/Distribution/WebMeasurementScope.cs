namespace TailorFolio.Application.Distribution;

public sealed record WebMeasurementScope(Guid Distribution, Guid Revision, int PolicyVersion, int CollectionVersion,
    DateTimeOffset ExpiresAt, MeasurementSignals Signals = MeasurementSignals.WebActivity);

public interface IWebMeasurementScopes
{
    Task<WebMeasurementScope?> ReadWebScopeAsync(string reference, CancellationToken token);
}
