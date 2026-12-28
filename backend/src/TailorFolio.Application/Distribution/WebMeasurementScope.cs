namespace TailorFolio.Application.Distribution;

public sealed record WebMeasurementScope(Guid Distribution, Guid Revision, int PolicyVersion, int CollectionVersion,
    DateTimeOffset ExpiresAt);

public interface IWebMeasurementScopes
{
    Task<WebMeasurementScope?> ReadWebScopeAsync(string reference, CancellationToken token);
}
