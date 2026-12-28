namespace TailorFolio.Application.Distribution;

/// <summary>Records a post-consent page request and its first foreground signal per web navigation.</summary>
public interface IWebMeasurementRequests
{
    Task<bool> RecordAsync(string reference, WebNavigationConsent consent, CancellationToken token);
    Task<bool> RecordVisibilityAsync(string reference, WebNavigationConsent consent, CancellationToken token);
}

/// <summary>A short-lived recipient choice for one web navigation.</summary>
public sealed record WebNavigationConsent(WebMeasurementScope Scope, Guid Navigation, DateTimeOffset ExpiresAt);
