namespace TailorFolio.Persistence.Distribution;

internal sealed record WebLinkRequest(Guid WorkspaceId, Guid Distribution, Guid Occurrence, Guid Intent,
    Guid Revision, Guid Navigation, int PolicyVersion, int CollectionVersion, DateTimeOffset ObservedAt,
    DateTimeOffset DetailUntil, DateTimeOffset AggregateUntil, bool Pending = false, bool FromPdf = false);
