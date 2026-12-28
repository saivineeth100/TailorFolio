using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using TailorFolio.Application.Distribution;

namespace TailorFolio.Public.Measurement;

public sealed record WebMeasurementNotice(string Notice, string Challenge, DateTimeOffset ExpiresAt);
public sealed record WebMeasurementChoice(string? Challenge, bool Accepted);
public sealed record WebMeasurementConsent(string Proof, DateTimeOffset ExpiresAt);

/// <summary>A short-lived recipient choice for one web navigation. Signal verification is separate.</summary>
public sealed record WebNavigationConsent(WebMeasurementScope Scope, Guid Navigation, DateTimeOffset ExpiresAt);

public sealed class WebMeasurementContexts(IWebMeasurementScopes scopes, IDataProtectionProvider protection, TimeProvider clock)
{
    private const int MaxProofLength = 4096;
    private static readonly TimeSpan NoticeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan NavigationLifetime = TimeSpan.FromMinutes(30);

    private readonly IDataProtector offers = protection.CreateProtector("TailorFolio.WebMeasurement.Offer.v1");
    private readonly IDataProtector consents = protection.CreateProtector("TailorFolio.WebMeasurement.Consent.v1");

    public async Task<WebMeasurementNotice?> OfferAsync(string reference, CancellationToken token)
    {
        var scope = await scopes.ReadWebScopeAsync(reference, token);
        var now = clock.GetUtcNow();
        if (scope is null || scope.ExpiresAt <= now) return null;
        var expiry = Earlier(scope.ExpiresAt, now.Add(NoticeLifetime));
        var ticket = new WebNavigationConsent(scope, Guid.NewGuid(), expiry);
        return new("Allow optional measurement of visits to this shared resume.",
            offers.Protect(JsonSerializer.Serialize(ticket)), expiry);
    }

    public async Task<WebMeasurementConsent?> AcceptAsync(string reference, string? challenge, CancellationToken token)
    {
        var ticket = await ReadCurrentAsync(reference, challenge, offers, token);
        if (ticket is null) return null;

        // Keep retries for the same challenge on the same navigation and expiry.
        var expiry = Earlier(ticket.Scope.ExpiresAt, ticket.ExpiresAt.Add(NavigationLifetime - NoticeLifetime));
        var consent = ticket with { ExpiresAt = expiry };
        return new(consents.Protect(JsonSerializer.Serialize(consent)), expiry);
    }

    /// <summary>Checks current recipient choice. Callers still need to verify the signal at intake.</summary>
    public Task<WebNavigationConsent?> VerifyAsync(string reference, string? proof, CancellationToken token) =>
        ReadCurrentAsync(reference, proof, consents, token);

    private async Task<WebNavigationConsent?> ReadCurrentAsync(string reference, string? value,
        IDataProtector protector, CancellationToken token)
    {
        if (value is not { Length: > 0 and <= MaxProofLength }) return null;
        WebNavigationConsent? ticket;
        try
        {
            ticket = JsonSerializer.Deserialize<WebNavigationConsent>(protector.Unprotect(value));
        }
        catch (Exception error) when (error is CryptographicException or FormatException or JsonException)
        {
            return null;
        }

        if (ticket is null || ticket.ExpiresAt <= clock.GetUtcNow()) return null;
        var current = await scopes.ReadWebScopeAsync(reference, token);
        return current == ticket.Scope && clock.GetUtcNow() < ticket.ExpiresAt ? ticket : null;
    }

    private static DateTimeOffset Earlier(DateTimeOffset left, DateTimeOffset right) => left < right ? left : right;
}
