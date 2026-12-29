using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using TailorFolio.Application.Distribution;

namespace TailorFolio.Public.Measurement;

public sealed record ViewerMeasurementNotice(string Notice, string Challenge, DateTimeOffset ExpiresAt);
public sealed record ViewerMeasurementChoice(string? Challenge, bool Accepted);
public sealed record ViewerMeasurementConsent(string Proof, DateTimeOffset ExpiresAt, bool PageVisibilityAllowed);
public sealed record ViewerMeasurementSignal(string? Proof);
public sealed record ViewerPageSignal(string? Proof, int Page);

/// <summary>Issues purpose-specific consent for one hosted PDF artifact and viewer session.</summary>
public sealed class ViewerMeasurementContexts(IViewerMeasurement viewer, ISharePdfFiles pdfFiles,
    IDataProtectionProvider protection, TimeProvider clock)
{
    private static readonly TimeSpan NoticeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(30);

    private readonly IDataProtector offers = protection.CreateProtector("TailorFolio.ViewerMeasurement.Offer.v1");
    private readonly IDataProtector consents = protection.CreateProtector("TailorFolio.ViewerMeasurement.Consent.v1");

    public async Task<ViewerMeasurementNotice?> OfferAsync(string reference, CancellationToken token)
    {
        var scope = await viewer.ReadViewerScopeAsync(reference, token);
        var now = clock.GetUtcNow();
        if (scope is null || scope.ExpiresAt <= now) return null;
        var expiry = Earlier(scope.ExpiresAt, now.Add(NoticeLifetime));
        var includesPages = await pdfFiles.ReadPageCountAsync(scope.PdfJob, token) is not null;
        var offer = new ViewerMeasurementSession(scope, Guid.NewGuid(), expiry, includesPages);
        var notice = includesPages
            ? "Allow optional measurement of this visit and which PDF pages appear in the viewer."
            : "Allow optional measurement of this visit to the hosted PDF viewer.";
        return new(notice, offers.Protect(JsonSerializer.Serialize(offer)), expiry);
    }

    public async Task<ViewerMeasurementConsent?> AcceptAsync(string reference, string? challenge, CancellationToken token)
    {
        var offer = await ReadCurrentAsync(reference, challenge, offers, token);
        if (offer is null) return null;

        // Use the expiry from the offer so retries keep the same session and deadline.
        var expiry = Earlier(offer.Scope.ExpiresAt, offer.ExpiresAt.Add(SessionLifetime - NoticeLifetime));
        var consent = offer with { ExpiresAt = expiry };
        return new(consents.Protect(JsonSerializer.Serialize(consent)), expiry, consent.PageVisibilityAllowed);
    }

    public Task<ViewerMeasurementSession?> VerifyAsync(string reference, string? proof, CancellationToken token) =>
        ReadCurrentAsync(reference, proof, consents, token);

    private async Task<ViewerMeasurementSession?> ReadCurrentAsync(string reference, string? value,
        IDataProtector protector, CancellationToken token)
    {
        var ticket = MeasurementTickets.Read<ViewerMeasurementSession>(value, protector);
        if (ticket is null || ticket.ExpiresAt <= clock.GetUtcNow()) return null;
        var scope = await viewer.ReadViewerScopeAsync(reference, token);
        return scope == ticket.Scope && ticket.ExpiresAt > clock.GetUtcNow() ? ticket : null;
    }

    private static DateTimeOffset Earlier(DateTimeOffset left, DateTimeOffset right) => left < right ? left : right;
}
