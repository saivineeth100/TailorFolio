using TailorFolio.Application.Distribution;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Seeding;

namespace TailorFolio.Persistence.Distribution;

internal sealed record PublishedResume(int Id, string Bundle, Guid? RevisionId, Guid? PublicationId)
{
    internal const int Homepage = 1;
}

internal sealed class PublishedResumeStore(AccountContext db) : IPublishedResume
{
    public Task<string?> ReadAsync(CancellationToken token) =>
        db.Set<PublishedResume>().Where(row => row.Id == PublishedResume.Homepage)
            .Select(row => row.Bundle).SingleOrDefaultAsync(token);
}

public sealed record DemoPublication(bool Enabled)
{
    public bool Allows(string actor, Guid workspace) =>
        Enabled && actor == DemoUserSeed.Administrator && workspace == DemoUserSeed.Team;
}

internal sealed class HomepagePublisher(AccountContext db, TimeProvider clock, DemoPublication? demo = null) : IHomepagePublisher
{
    private async Task<bool> AuthorizedAsync(Owner owner, Guid draft, CancellationToken token)
    {
        if (owner.Actor == AccountContext.SharedEditorId) return false;
        var admins = await db.LockActiveAdminsAsync(clock.GetUtcNow(), token);
        if (demo?.Allows(owner.Actor, owner.Workspace) == true)
            await db.SetScopeAsync("app.demo_publication", "enabled", token);
        else if (!await admins.ContainsAsync(owner.Actor, token)) return false;
        return await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Manage)
            && await db.Set<DraftRow>().AnyAsync(row => row.WorkspaceId == owner.Workspace && row.Id == draft, token);
    }

    public async Task<HomepageState?> StateAsync(Owner owner, Guid draft, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (!await AuthorizedAsync(owner, draft, token)) return null;
        return await db.Set<PublishedResume>().Select(page => new HomepageState(page.PublicationId,
            db.Set<RevisionRow>().Any(row => row.WorkspaceId == owner.Workspace && row.DraftId == draft &&
                row.Id == page.RevisionId) ? page.RevisionId : null)).SingleOrDefaultAsync(token) ?? new HomepageState(null, null);
    }

    public async Task<HomepageState?> PublishAsync(Owner owner, Guid draft, Guid revision, Guid? expected, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (!await AuthorizedAsync(owner, draft, token)) return null;
        var publication = await db.Workspaces.Where(w => w.Id == owner.Workspace)
            .Select(w => AccountContext.PublishHomepage(w.Id, draft, revision, expected))
            .SingleOrDefaultAsync(token);
        if (publication is null) return null;
        await transaction.CommitAsync(token);
        return new HomepageState(publication, revision);
    }
}
