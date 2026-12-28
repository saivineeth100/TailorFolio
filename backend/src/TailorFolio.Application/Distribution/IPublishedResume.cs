using TailorFolio.Application.Operations;

namespace TailorFolio.Application.Distribution;

/// <summary>Reads the recipient bundle explicitly published at the site root.</summary>
public interface IPublishedResume
{
    Task<string?> ReadAsync(CancellationToken token);
}

/// <summary>Identifies a publication and its revision when it belongs to the requested draft.</summary>
public sealed record HomepageState(Guid? PublicationId, Guid? RevisionId);

/// <summary>Manages the site default using only the administrator's frozen recipient revisions.</summary>
public interface IHomepagePublisher
{
    Task<HomepageState?> StateAsync(Owner owner, Guid draft, CancellationToken token);
    Task<HomepageState?> PublishAsync(Owner owner, Guid draft, Guid revision, Guid? expected, CancellationToken token);
}
