namespace TailorFolio.Persistence.Distribution;

internal sealed record PdfViewerRequest(Guid WorkspaceId, Guid Distribution, Guid Session, Guid Revision, Guid PdfJob,
    int PolicyVersion, int CollectionVersion, DateTimeOffset ObservedAt, DateTimeOffset DetailUntil,
    DateTimeOffset AggregateUntil);
