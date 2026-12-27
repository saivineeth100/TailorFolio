namespace TailorFolio.Application.Distribution;

public enum LinkDelivery { Direct, Unmeasured, Disabled }

public sealed record DistributionLinkChoice(string Slot, LinkDelivery Mode);

public sealed record DistributionLink(Guid Occurrence, string Slot, string Destination, LinkDelivery Mode,
    string? RedirectPath, bool Disabled);
