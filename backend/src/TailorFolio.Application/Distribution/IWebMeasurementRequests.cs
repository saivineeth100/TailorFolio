namespace TailorFolio.Application.Distribution;

/// <summary>Records one raw post-consent page request per verified web navigation.</summary>
public interface IWebMeasurementRequests
{
    Task<bool> RecordAsync(string reference, WebNavigationConsent consent, CancellationToken token);
}

/// <summary>A short-lived recipient choice for one web navigation.</summary>
public sealed record WebNavigationConsent(WebMeasurementScope Scope, Guid Navigation, DateTimeOffset ExpiresAt);
