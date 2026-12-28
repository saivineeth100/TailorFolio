using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using TailorFolio.Application.Distribution;

namespace TailorFolio.Public.Measurement;

public sealed record WebMeasurementNotice(string Notice, string Challenge, DateTimeOffset ExpiresAt, Guid SessionScope);
public sealed record WebMeasurementChoice(string? Challenge, bool Accepted, string? Session = null);
public sealed record WebMeasurementConsent(string Proof, DateTimeOffset ExpiresAt);

public sealed record WebMeasurementSignal(string? Proof);

public sealed record WebMeasurementSession(string Handle, DateTimeOffset ExpiresAt);

public sealed class WebMeasurementContexts(IWebMeasurementScopes scopes, IDataProtectionProvider protection, TimeProvider clock,
    MeasurementPolicy policy)
{
    private const int MaxProofLength = 4096;
    private static readonly TimeSpan NoticeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan NavigationLifetime = TimeSpan.FromMinutes(30);

    private static readonly TimeSpan PixelLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SessionInactivity = TimeSpan.FromMinutes(30);

    private readonly IDataProtector pixels = protection.CreateProtector("TailorFolio.WebMeasurement.Pixel.v1");
    private readonly IDataProtector sessions = protection.CreateProtector("TailorFolio.WebMeasurement.Session.v1");
    private readonly IDataProtector offers = protection.CreateProtector("TailorFolio.WebMeasurement.Offer.v1");
    private readonly IDataProtector consents = protection.CreateProtector("TailorFolio.WebMeasurement.Consent.v1");

    public async Task<WebMeasurementNotice?> OfferAsync(string reference, CancellationToken token)
    {
        var scope = await scopes.ReadWebScopeAsync(reference, token);
        var now = clock.GetUtcNow();
        if (scope is null || scope.ExpiresAt <= now) return null;
        var expiry = Earlier(scope.ExpiresAt, now.Add(NoticeLifetime));
        var ticket = new WebNavigationConsent(scope, Guid.NewGuid(), expiry, PixelAllowed: policy.PixelAvailable);
        var notice = "Allow optional measurement of visits to this shared resume. Reloads in this tab can be grouped for 30 minutes after the last recorded visit.";
        if (ticket.PixelAllowed) notice += " Measurement includes a small image request from TailorFolio.";
        return new(notice, offers.Protect(JsonSerializer.Serialize(ticket)), expiry, scope.Distribution);
    }

    public async Task<WebMeasurementConsent?> AcceptAsync(string reference, string? challenge, string? session, CancellationToken token)
    {
        var ticket = await ReadCurrentAsync(reference, challenge, offers, token);
        if (ticket is null) return null;

        // Keep retries for the same challenge on the same navigation and expiry.
        var expiry = Earlier(ticket.Scope.ExpiresAt, ticket.ExpiresAt.Add(NavigationLifetime - NoticeLifetime));
        var previous = Unprotect<SessionTicket>(session, sessions);
        var continuation = previous is not null && previous.Scope == ticket.Scope &&
            previous.Session.ExpiresAt > clock.GetUtcNow() ? previous.Session : null;
        var consent = ticket with { ExpiresAt = expiry, Session = continuation };
        return new(consents.Protect(JsonSerializer.Serialize(consent)), expiry);
    }

    public WebMeasurementSession? ContinueSession(WebMeasurementScope scope, WebPageRequestReceipt receipt)
    {
        var expiry = Earlier(scope.ExpiresAt, receipt.ObservedAt.Add(SessionInactivity));
        if (receipt.Session is not { } session || expiry <= clock.GetUtcNow()) return null;
        var ticket = new SessionTicket(scope, new WebSessionContinuation(session, expiry));
        return new(sessions.Protect(JsonSerializer.Serialize(ticket)), expiry);
    }

    public string? IssuePixel(WebNavigationConsent consent, WebPageRequestReceipt receipt)
    {
        var expiry = Earlier(consent.ExpiresAt, receipt.ObservedAt.Add(PixelLifetime));
        if (!policy.PixelAvailable || !consent.PixelAllowed || expiry <= clock.GetUtcNow()) return null;
        var ticket = consent with { ExpiresAt = expiry, Session = null };
        return pixels.Protect(JsonSerializer.Serialize(ticket));
    }

    public Task<WebNavigationConsent?> VerifyPixelAsync(string reference, string? pixel, CancellationToken token) =>
        policy.PixelAvailable ? ReadCurrentAsync(reference, pixel, pixels, token) :
            Task.FromResult<WebNavigationConsent?>(null);

    /// <summary>Checks current recipient choice. Callers still need to verify the signal at intake.</summary>
    public Task<WebNavigationConsent?> VerifyAsync(string reference, string? proof, CancellationToken token) =>
        ReadCurrentAsync(reference, proof, consents, token);

    private async Task<WebNavigationConsent?> ReadCurrentAsync(string reference, string? value,
        IDataProtector protector, CancellationToken token)
    {
        var ticket = Unprotect<WebNavigationConsent>(value, protector);
        if (ticket is null || ticket.ExpiresAt <= clock.GetUtcNow()) return null;
        var current = await scopes.ReadWebScopeAsync(reference, token);
        return current == ticket.Scope && clock.GetUtcNow() < ticket.ExpiresAt ? ticket : null;
    }

    private static T? Unprotect<T>(string? value, IDataProtector protector) where T : class
    {
        if (value is not { Length: > 0 and <= MaxProofLength }) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(protector.Unprotect(value));
        }
        catch (Exception error) when (error is CryptographicException or FormatException or JsonException)
        {
            return null;
        }
    }

    private sealed record SessionTicket(WebMeasurementScope Scope, WebSessionContinuation Session);

    private static DateTimeOffset Earlier(DateTimeOffset left, DateTimeOffset right) => left < right ? left : right;
}
