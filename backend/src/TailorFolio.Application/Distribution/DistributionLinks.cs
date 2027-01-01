namespace TailorFolio.Application.Distribution;

/// <summary>A PDF link is bound to one staged artifact and one approved slot.</summary>
public sealed record PdfLinkTicket(string Reference, Guid Job, string Slot);

public interface IPdfLinkTokens
{
    string Protect(PdfLinkTicket ticket);
    PdfLinkTicket? Read(string token);
}

public sealed record PdfLinkTarget(string Destination, WebMeasurementScope? Measurement);

public enum LinkDelivery { Direct, Unmeasured, Disabled }

public sealed record DistributionLinkChoice(string Slot, LinkDelivery Mode);

public sealed record DistributionLink(Guid Occurrence, string Slot, string Destination, LinkDelivery Mode,
    string? RedirectPath, bool Disabled);
