using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using TailorFolio.Application.Distribution;

namespace TailorFolio.Public.Measurement;

public sealed record WebMeasurementNotice(string Notice, string Challenge, DateTimeOffset ExpiresAt, Guid SessionScope,
    WebMeasurementConsent? Automatic = null);
public sealed record WebMeasurementChoice(string? Challenge, bool Accepted, string? Session = null);
public sealed record WebMeasurementConsent(string Proof, DateTimeOffset ExpiresAt, bool WebActivityAllowed, bool LinkAllowed);

public sealed record WebMeasurementSignal(string? Proof);
public sealed record WebLinkSignal(string? Proof, string? Slot, Guid Intent);

public sealed record WebMeasurementSession(string Handle, DateTimeOffset ExpiresAt);

public sealed class WebMeasurementContexts(IWebMeasurementScopes scopes, IDataProtectionProvider protection, TimeProvider clock,
    MeasurementPolicy policy)
{
    private static readonly TimeSpan NoticeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan NavigationLifetime = TimeSpan.FromMinutes(30);

    private static readonly TimeSpan PixelLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SessionInactivity = TimeSpan.FromMinutes(30);

    private readonly IDataProtector pixels = protection.CreateProtector("TailorFolio.WebMeasurement.Pixel.v1");
    private readonly IDataProtector sessions = protection.CreateProtector("TailorFolio.WebMeasurement.Session.v1");
    private readonly IDataProtector offers = protection.CreateProtector("TailorFolio.WebMeasurement.Offer.v1");
    private readonly IDataProtector consents = protection.CreateProtector(
        policy.Automatic ? "TailorFolio.WebMeasurement.Automatic.v1" : "TailorFolio.WebMeasurement.Consent.v1");

    public async Task<WebMeasurementNotice?> OfferAsync(string reference, CancellationToken token)
    {
        var scope = await scopes.ReadWebScopeAsync(reference, token);
        var now = clock.GetUtcNow();
        if (scope is null || scope.ExpiresAt <= now) return null;
        var expiry = Earlier(scope.ExpiresAt, now.Add(NoticeLifetime));
        var webActivity = scope.Signals.HasFlag(MeasurementSignals.WebActivity);
        var links = scope.Signals.HasFlag(MeasurementSignals.LinkRequests);
        var ticket = new WebNavigationConsent(scope, Guid.NewGuid(), expiry, PixelAllowed: webActivity && policy.PixelAvailable);
        if (policy.Automatic)
        {
            var until = Earlier(scope.ExpiresAt, now.Add(NavigationLifetime));
            var proof = consents.Protect(JsonSerializer.Serialize(ticket with { ExpiresAt = until }));
            var signals = webActivity && links ? "Visits and direct link clicks" : webActivity ? "Visits" : "Direct link clicks";
            return new(signals + " are measured.", "", until, scope.Distribution, new(proof, until, webActivity, links));
        }
        var notice = (webActivity, links) switch
        {
            (true, true) => "Allow optional measurement of visits and opening direct web links in this shared resume.",
            (true, false) => "Allow optional measurement of visits to this shared resume.",
            _ => "Allow optional measurement when you open direct web links in this shared resume."
        };
        if (webActivity) notice += " Reloads in this tab can be grouped for 30 minutes after the last recorded visit.";
        if (ticket.PixelAllowed) notice += " Measurement includes a small image request from TailorFolio.";
        return new(notice, offers.Protect(JsonSerializer.Serialize(ticket)), expiry, scope.Distribution);
    }

    public async Task<WebMeasurementConsent?> AcceptAsync(string reference, string? challenge, string? session, CancellationToken token)
    {
        if (policy.Automatic) return null;
        var ticket = await ReadCurrentAsync(reference, challenge, offers, token);
        if (ticket is null) return null;

        // Keep retries for the same challenge on the same navigation and expiry.
        var expiry = Earlier(ticket.Scope.ExpiresAt, ticket.ExpiresAt.Add(NavigationLifetime - NoticeLifetime));
        var previous = MeasurementTickets.Read<SessionTicket>(session, sessions);
        var continuation = previous is not null && previous.Scope == ticket.Scope &&
            previous.Session.ExpiresAt > clock.GetUtcNow() ? previous.Session : null;
        var consent = ticket with { ExpiresAt = expiry, Session = continuation };
        return new(consents.Protect(JsonSerializer.Serialize(consent)), expiry,
            ticket.Scope.Signals.HasFlag(MeasurementSignals.WebActivity), ticket.Scope.Signals.HasFlag(MeasurementSignals.LinkRequests));
    }

    public WebMeasurementSession? ContinueSession(WebMeasurementScope scope, WebPageRequestReceipt receipt)
    {
        var expiry = Earlier(scope.ExpiresAt, receipt.ObservedAt.Add(SessionInactivity));
        if (policy.Automatic || receipt.Session is not { } session || expiry <= clock.GetUtcNow()) return null;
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
        var ticket = MeasurementTickets.Read<WebNavigationConsent>(value, protector);
        if (ticket is null || ticket.ExpiresAt <= clock.GetUtcNow()) return null;
        var current = await scopes.ReadWebScopeAsync(reference, token);
        return current == ticket.Scope && clock.GetUtcNow() < ticket.ExpiresAt ? ticket : null;
    }

    private sealed record SessionTicket(WebMeasurementScope Scope, WebSessionContinuation Session);

    private static DateTimeOffset Earlier(DateTimeOffset left, DateTimeOffset right) => left < right ? left : right;
}
