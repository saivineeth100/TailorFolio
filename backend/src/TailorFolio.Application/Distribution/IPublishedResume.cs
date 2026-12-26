namespace TailorFolio.Application.Distribution;

/// <summary>Reads the recipient bundle explicitly published at the site root.</summary>
public interface IPublishedResume
{
    Task<string?> ReadAsync(CancellationToken token);
}
