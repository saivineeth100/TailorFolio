namespace TailorFolio.Persistence.Distribution;

internal sealed record PdfDownloadRequest(Guid WorkspaceId, Guid Distribution, Guid Intent, Guid Revision, Guid PdfJob,
    int PolicyVersion, int CollectionVersion, DateTimeOffset ObservedAt, DateTimeOffset DetailUntil,
    DateTimeOffset AggregateUntil);
