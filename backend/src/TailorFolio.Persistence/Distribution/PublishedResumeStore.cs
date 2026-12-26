using TailorFolio.Application.Distribution;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Distribution;

internal sealed record PublishedResume(int Id, string Bundle)
{
    internal const int Homepage = 1;
}

internal sealed class PublishedResumeStore(AccountContext db) : IPublishedResume
{
    public Task<string?> ReadAsync(CancellationToken token) =>
        db.Set<PublishedResume>().Where(row => row.Id == PublishedResume.Homepage)
            .Select(row => row.Bundle).SingleOrDefaultAsync(token);
}
