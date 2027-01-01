namespace TailorFolio.Application.Distribution;

/// <summary>Records a post-consent page request and its first foreground and pixel signals, plus approved link activations.</summary>
public interface IWebMeasurementRequests
{
    Task<WebPageRequestReceipt?> RecordAsync(string reference, WebNavigationConsent consent, CancellationToken token);
    Task<bool> RecordVisibilityAsync(string reference, WebNavigationConsent consent, CancellationToken token);
    Task<bool> RecordPdfLinkAsync(PdfLinkTicket ticket, WebMeasurementScope scope, CancellationToken token);
    Task<bool> RecordLinkAsync(string reference, WebNavigationConsent consent, string slot, Guid intent, CancellationToken token);
    Task RecordPixelAsync(string reference, WebNavigationConsent consent, CancellationToken token);
}

public sealed record WebPageRequestReceipt(Guid? Session, DateTimeOffset ObservedAt);

public sealed record WebSessionContinuation(Guid Id, DateTimeOffset ExpiresAt);

/// <summary>A short-lived recipient choice for one web navigation.</summary>
public sealed record WebNavigationConsent(WebMeasurementScope Scope, Guid Navigation, DateTimeOffset ExpiresAt,
    WebSessionContinuation? Session = null, bool PixelAllowed = false);
