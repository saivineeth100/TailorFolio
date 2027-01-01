using System.Data.Common;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Distribution;
using TailorFolio.Public.Measurement;

namespace TailorFolio.Public.Controllers;

[ApiController]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("/r/{reference}")]
public sealed class RecipientDistributionController(IRecipientDistributions distributions,
    WebMeasurementContexts measurement, IWebMeasurementRequests requests,
    ViewerMeasurementContexts viewerMeasurement, IViewerMeasurement viewerRequests,
    ILogger<RecipientDistributionController> logger) : ControllerBase
{
    private bool MeasurementDeclined => Request.Headers["Sec-GPC"] == "1" || Request.Headers["DNT"] == "1";
    private const string PixelHeader = "X-TailorFolio-Pixel";
    private static readonly TimeSpan OptionalMeasurementTimeout = TimeSpan.FromSeconds(2);
    private static readonly byte[] TransparentPixel =
        Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");

    [HttpGet]
    [HttpGet("/v1/public/shares/{reference}")]
    public async Task<IActionResult> Read(string reference, CancellationToken token)
    {
        PreventDisclosure();
        var bundle = await distributions.ReadAsync(reference, token);
        return bundle is null ? NotFound() : Content(bundle, "application/json");
    }

    [HttpGet("/v1/public/shares/{reference}/measurement")]
    public async Task<ActionResult<WebMeasurementNotice>> ReadMeasurementNotice(string reference, CancellationToken token)
    {
        PreventDisclosure();
        if (MeasurementDeclined) return NoContent();
        var notice = await measurement.OfferAsync(reference, token);
        return notice is null ? NotFound() : Ok(notice);
    }

    [HttpPost("/v1/public/shares/{reference}/measurement")]
    [RequestSizeLimit(16384)]
    [IgnoreAntiforgeryToken] // An explicit share challenge authorizes this anonymous POST.
    public async Task<ActionResult<WebMeasurementConsent>> ChooseMeasurement(string reference, WebMeasurementChoice choice, CancellationToken token)
    {
        PreventDisclosure();
        if (MeasurementDeclined || !choice.Accepted) return NoContent();
        var consent = await measurement.AcceptAsync(reference, choice.Challenge, choice.Session, token);
        return consent is null ? NotFound() : Ok(consent);
    }

    [HttpPost("/v1/public/shares/{reference}/measurement/page-request")]
    [RequestSizeLimit(8192)]
    [IgnoreAntiforgeryToken] // The share-scoped proof authorizes this anonymous POST.
    public async Task<IActionResult> RecordPageRequest(string reference, WebMeasurementSignal signal, CancellationToken token)
    {
        PreventDisclosure();
        var consent = await measurement.VerifyAsync(reference, signal.Proof, token);
        if (consent is null) return NotFound();
        var receipt = await requests.RecordAsync(reference, consent, token);
        if (receipt is null) return NotFound();

        if (measurement.ContinueSession(consent.Scope, receipt) is { } session)
        {
            Response.Headers["X-TailorFolio-Session"] = session.Handle;
            Response.Headers["X-TailorFolio-Session-Expires"] = session.ExpiresAt.ToString("O", CultureInfo.InvariantCulture);
        }
        if (measurement.IssuePixel(consent, receipt) is { } pixel) Response.Headers[PixelHeader] = pixel;
        return NoContent();
    }

    [HttpGet("/v1/public/shares/{reference}/measurement/pixel")]
    [HttpHead("/v1/public/shares/{reference}/measurement/pixel")]
    public async Task<IActionResult> ReadMeasurementPixel(string reference, [FromHeader(Name = PixelHeader)] string? pixel,
        CancellationToken token)
    {
        PreventDisclosure();
        if (HttpMethods.IsGet(Request.Method) && pixel is not null &&
            !Request.Headers["Sec-Purpose"].ToString().Contains("prefetch", StringComparison.OrdinalIgnoreCase) &&
            !Request.Headers["Purpose"].ToString().Contains("prefetch", StringComparison.OrdinalIgnoreCase))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(OptionalMeasurementTimeout);
            try
            {
                var consent = await measurement.VerifyPixelAsync(reference, pixel, timeout.Token);
                if (consent is not null) await requests.RecordPixelAsync(reference, consent, timeout.Token);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                // A slow measurement store can be skipped independently of delivery.
            }
            catch (DbException)
            {
                logger.LogWarning("Optional web pixel measurement could not be recorded.");
            }
        }
        return File(TransparentPixel, "image/gif");
    }

    [HttpPost("/v1/public/shares/{reference}/measurement/page-visible")]
    [RequestSizeLimit(8192)]
    [IgnoreAntiforgeryToken] // The share-scoped proof authorizes this anonymous POST.
    public async Task<IActionResult> RecordPageVisibility(string reference, WebMeasurementSignal signal, CancellationToken token)
    {
        PreventDisclosure();
        var consent = await measurement.VerifyAsync(reference, signal.Proof, token);
        return consent is not null && await requests.RecordVisibilityAsync(reference, consent, token) ? NoContent() : NotFound();
    }

    [HttpPost("/v1/public/shares/{reference}/measurement/link-request")]
    [RequestSizeLimit(8192)]
    [IgnoreAntiforgeryToken] // The share-scoped proof authorizes this anonymous POST.
    public async Task<IActionResult> RecordWebLink(string reference, WebLinkSignal signal, CancellationToken token)
    {
        PreventDisclosure();
        if (signal.Slot is not { Length: > 0 and <= 64 } slot || slot.Contains('\0') || signal.Intent == Guid.Empty) return NotFound();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(OptionalMeasurementTimeout);
        try
        {
            var consent = await measurement.VerifyAsync(reference, signal.Proof, timeout.Token);
            return consent is not null && await requests.RecordLinkAsync(reference, consent, slot, signal.Intent, timeout.Token)
                ? NoContent() : NotFound();
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        catch (DbException)
        {
            logger.LogWarning("Optional web link measurement could not be recorded.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpGet("/v1/public/shares/{reference}/pdf")]
    public async Task<ActionResult<RecipientPdfAccess>> ReadPdfAccess(string reference, CancellationToken token)
    {
        PreventDisclosure();
        var access = await distributions.ReadPdfAccessAsync(reference, token);
        return access is null ? NotFound() : Ok(access);
    }

    [HttpGet("/v1/public/shares/{reference}/pdf/measurement")]
    public async Task<ActionResult<ViewerMeasurementNotice>> ReadViewerNotice(string reference, CancellationToken token)
    {
        PreventDisclosure();
        if (MeasurementDeclined) return NoContent();
        var notice = await viewerMeasurement.OfferAsync(reference, token);
        return notice is null ? NotFound() : Ok(notice);
    }

    [HttpPost("/v1/public/shares/{reference}/pdf/measurement")]
    [RequestSizeLimit(8192)]
    [IgnoreAntiforgeryToken] // The viewer challenge authorizes this anonymous POST.
    public async Task<ActionResult<ViewerMeasurementConsent>> ChooseViewerMeasurement(string reference,
        ViewerMeasurementChoice choice, CancellationToken token)
    {
        PreventDisclosure();
        if (MeasurementDeclined || !choice.Accepted) return NoContent();
        var consent = await viewerMeasurement.AcceptAsync(reference, choice.Challenge, token);
        return consent is null ? NotFound() : Ok(consent);
    }

    [HttpPost("/v1/public/shares/{reference}/pdf/measurement/viewer-request")]
    [RequestSizeLimit(8192)]
    [IgnoreAntiforgeryToken] // The viewer-scoped proof authorizes this anonymous POST.
    public async Task<IActionResult> RecordViewerRequest(string reference, ViewerMeasurementSignal signal, CancellationToken token)
    {
        PreventDisclosure();
        var session = await viewerMeasurement.VerifyAsync(reference, signal.Proof, token);
        return session is not null && await viewerRequests.RecordViewerAsync(reference, session, token) ? NoContent() : NotFound();
    }

    [HttpPost("/v1/public/shares/{reference}/pdf/measurement/page-visible")]
    [RequestSizeLimit(8192)]
    [IgnoreAntiforgeryToken] // The viewer-scoped proof authorizes this anonymous POST.
    public async Task<IActionResult> RecordViewerPage(string reference, ViewerPageSignal signal, CancellationToken token)
    {
        PreventDisclosure();
        var session = await viewerMeasurement.VerifyAsync(reference, signal.Proof, token);
        return session is not null && await viewerRequests.RecordPageAsync(reference, session, signal.Page, token)
            ? NoContent() : NotFound();
    }

    [HttpGet("/viewer/{reference}/file")]
    public async Task<IActionResult> ReadPdf(string reference, CancellationToken token)
    {
        PreventDisclosure();
        var pdf = await distributions.ReadPdfAsync(reference, download: false, token);
        return pdf is null ? NotFound() : File(pdf, "application/pdf", enableRangeProcessing: true);
    }

    [HttpGet("/viewer/{reference}/download")]
    public async Task<IActionResult> DownloadPdf(string reference, CancellationToken token)
    {
        PreventDisclosure();
        var pdf = await distributions.ReadPdfAsync(reference, download: true, token);
        return pdf is null ? NotFound() : File(pdf, "application/pdf", "resume.pdf");
    }

    [HttpPost("/viewer/{reference}/download")]
    [RequestSizeLimit(8192)]
    [IgnoreAntiforgeryToken] // The share capability authorizes delivery and the optional proof authorizes measurement.
    public async Task<IActionResult> DownloadPdfWithIntent(string reference, [FromForm] string? proof,
        [FromForm] string? intent, CancellationToken token)
    {
        PreventDisclosure();
        var pdf = await distributions.ReadPdfAsync(reference, download: true, token);
        if (pdf is null) return NotFound();

        try
        {
            if (Guid.TryParseExact(intent, "D", out var id) && id != Guid.Empty)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(OptionalMeasurementTimeout);
                var consent = await viewerMeasurement.VerifyAsync(reference, proof, timeout.Token);
                if (consent is not null) await viewerRequests.RecordDownloadAsync(reference, consent, id, timeout.Token);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            // The attachment can still be delivered if the measurement window elapses.
        }
        catch (DbException)
        {
            logger.LogWarning("Optional PDF download measurement could not be recorded.");
        }
        catch
        {
            await pdf.DisposeAsync();
            throw;
        }
        return File(pdf, "application/pdf", "resume.pdf");
    }

    [HttpGet("/l/pdf/{host}/{ticket}")]
    public async Task<IActionResult> ResolvePdfLink(string host, string ticket, [FromServices] IPdfLinkTokens tokens,
        CancellationToken token)
    {
        PreventDisclosure();
        if (tokens.Read(ticket) is not { } link ||
            await distributions.ResolvePdfLinkAsync(link, token) is not { } target ||
            !string.Equals(new Uri(target.Destination).IdnHost, host, StringComparison.OrdinalIgnoreCase))
            return NotFound();

        if (target.Measurement is { } scope && !MeasurementDeclined && HttpMethods.IsGet(Request.Method) &&
            Request.Cookies["tf-measurement-off"] != "1" && !Request.Headers.ContainsKey("Purpose") &&
            !Request.Headers.ContainsKey("Sec-Purpose"))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(OptionalMeasurementTimeout);
            try
            {
                await requests.RecordPdfLinkAsync(link, scope, timeout.Token);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                // Never block access to the approved site on optional measurement.
            }
            catch (DbException)
            {
                logger.LogWarning("Optional PDF link measurement could not be recorded.");
            }
        }
        return Redirect(target.Destination);
    }

    [HttpGet("/l/{reference}")]
    public async Task<IActionResult> ResolveLink(string reference, CancellationToken token)
    {
        PreventDisclosure();
        var destination = await distributions.ResolveLinkAsync(reference, token);
        return destination is null ? NotFound() : Redirect(destination);
    }

    private void PreventDisclosure()
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }
}
