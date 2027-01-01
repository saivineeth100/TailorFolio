using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using TailorFolio.Application.Distribution;

namespace TailorFolio.Public.Measurement;

public sealed record ViewerMeasurementNotice(string Notice, string Challenge, DateTimeOffset ExpiresAt,
    ViewerMeasurementConsent? Automatic = null);
public sealed record ViewerMeasurementChoice(string? Challenge, bool Accepted);
public sealed record ViewerMeasurementConsent(string Proof, DateTimeOffset ExpiresAt, bool PageVisibilityAllowed,
    bool ViewerActivityAllowed, bool DownloadAllowed, bool PdfLinksAllowed = false);
public sealed record ViewerMeasurementSignal(string? Proof);
public sealed record ViewerPageSignal(string? Proof, int Page);

/// <summary>Issues purpose-specific consent for one hosted PDF artifact and viewer session.</summary>
public sealed class ViewerMeasurementContexts(IViewerMeasurement viewer, ISharePdfFiles pdfFiles,
    IDataProtectionProvider protection, TimeProvider clock, MeasurementPolicy policy)
{
    private static readonly TimeSpan NoticeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(30);

    private readonly IDataProtector offers = protection.CreateProtector("TailorFolio.ViewerMeasurement.Offer.v1");
    private readonly IDataProtector consents = protection.CreateProtector(
        policy.Automatic ? "TailorFolio.ViewerMeasurement.Automatic.v1" : "TailorFolio.ViewerMeasurement.Consent.v1");

    public async Task<ViewerMeasurementNotice?> OfferAsync(string reference, CancellationToken token)
    {
        var scope = await viewer.ReadViewerScopeAsync(reference, token);
        var now = clock.GetUtcNow();
        if (scope is null || scope.ExpiresAt <= now) return null;
        var expiry = Earlier(scope.ExpiresAt, now.Add(NoticeLifetime));
        var includesViewer = scope.Signals.HasFlag(MeasurementSignals.ViewerActivity);
        var includesPages = includesViewer && await pdfFiles.ReadPageCountAsync(scope.PdfJob, token) is not null;
        var offer = new ViewerMeasurementSession(scope, Guid.NewGuid(), expiry, includesPages);
        var includesDownload = scope.Signals.HasFlag(MeasurementSignals.DownloadRequests);
        if (policy.Automatic)
        {
            var until = Earlier(scope.ExpiresAt, now.Add(SessionLifetime));
            var proof = consents.Protect(JsonSerializer.Serialize(offer with { ExpiresAt = until }));
            var signals = new List<string>();
            if (includesViewer) signals.Add("viewer visits");
            if (includesPages) signals.Add("visible pages");
            if (includesDownload) signals.Add("download requests");
            var links = scope.Signals.HasFlag(MeasurementSignals.PdfLinkRequests);
            if (links) signals.Add("PDF link requests");
            return new($"This PDF measures {string.Join(", ", signals)}.", "", until,
                new(proof, until, includesPages, includesViewer, includesDownload, links));
        }
        var notice = (includesPages, includesViewer, includesDownload) switch
        {
            (true, _, true) => "Allow optional measurement of this visit, visible PDF pages, and PDF downloads.",
            (true, _, false) => "Allow optional measurement of this visit and visible PDF pages.",
            (_, true, true) => "Allow optional measurement of this visit and PDF downloads.",
            (_, true, false) => "Allow optional measurement of this visit to the hosted PDF viewer.",
            _ => "Allow optional measurement when you download the PDF."
        };
        return new(notice, offers.Protect(JsonSerializer.Serialize(offer)), expiry);
    }

    public async Task<ViewerMeasurementConsent?> AcceptAsync(string reference, string? challenge, CancellationToken token)
    {
        if (policy.Automatic) return null;
        var offer = await ReadCurrentAsync(reference, challenge, offers, token);
        if (offer is null) return null;

        // Use the expiry from the offer so retries keep the same session and deadline.
        var expiry = Earlier(offer.Scope.ExpiresAt, offer.ExpiresAt.Add(SessionLifetime - NoticeLifetime));
        var consent = offer with { ExpiresAt = expiry };
        return new(consents.Protect(JsonSerializer.Serialize(consent)), expiry, consent.PageVisibilityAllowed,
            consent.Scope.Signals.HasFlag(MeasurementSignals.ViewerActivity),
            consent.Scope.Signals.HasFlag(MeasurementSignals.DownloadRequests));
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
