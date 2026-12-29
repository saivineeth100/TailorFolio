namespace TailorFolio.Persistence.Distribution;

internal sealed record PdfViewerPage(Guid WorkspaceId, Guid Distribution, Guid Session, int Page, DateTimeOffset ObservedAt);
