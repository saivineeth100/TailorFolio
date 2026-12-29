namespace TailorFolio.Persistence.Distribution;

internal sealed record WebPageRequest(Guid WorkspaceId, Guid Distribution, Guid Navigation, Guid Revision,
    int PolicyVersion, int CollectionVersion, DateTimeOffset ObservedAt, DateTimeOffset DetailUntil,
    DateTimeOffset AggregateUntil, DateTimeOffset? VisibleAt = null, Guid? Session = null, DateTimeOffset? PixelAt = null);
