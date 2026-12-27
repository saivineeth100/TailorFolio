using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Application.Distribution;

/// <summary>The trusted absolute base for links embedded in portable PDFs.</summary>
public sealed class DistributionLinkOrigin(string? configured)
{
    public Uri? Value { get; } = Parse(configured);

    private static Uri? Parse(string? configured)
    {
        if (string.IsNullOrEmpty(configured)) return null;
        if (DocumentDestinations.Web(configured) is { } valid && new Uri(valid) is { } origin &&
            origin.PathAndQuery == "/" && origin.Fragment.Length == 0 && (origin.Scheme == "https" || origin.IsLoopback))
            return origin;

        throw new InvalidOperationException("DistributionLinks:Origin must be an HTTPS origin or a loopback development origin.");
    }
}
