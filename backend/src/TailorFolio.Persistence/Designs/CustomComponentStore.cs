using System.Text.Json;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.Persistence.Designs;

internal sealed class CustomComponentStore(AccountContext db, TimeProvider clock) : ICustomComponents
{
    private const string Operation = "save-custom-component";

    public async Task<CustomComponentVersion?> ReadAsync(Owner owner, Guid id, int version, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var row = await Versions(owner, id).SingleOrDefaultAsync(row => row.Version == version, token);
        return row is null ? null : ToVersion(row);
    }

    public async Task<CustomComponentResult> SaveAsync(Owner owner, Guid id, SaveComponentVersion request, CancellationToken token)
    {
        if (id == Guid.Empty || request.RequestId == Guid.Empty || request.ExpectedVersion is < 0 or int.MaxValue ||
            request.Definition.ValueKind != JsonValueKind.Object)
            return new(null, "INVALID_COMPONENT");
        var recipe = request.Definition.GetRawText();
        if (CustomComponentDefinition.Read(recipe) is null) return new(null, "INVALID_COMPONENT");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");
        var fingerprint = DesignFingerprint.Create(new { id, request });
        var prior = await db.Receipts.AsNoTracking().SingleOrDefaultAsync(row => row.WorkspaceId == owner.Workspace &&
            row.Actor == owner.Actor && row.Client == owner.Client && row.Operation == Operation && row.Key == request.RequestId, token);
        if (prior is not null)
        {
            if (prior.Fingerprint != fingerprint) return new(null, "KEY_REUSED");
            var saved = await Versions(owner, id).SingleAsync(row => row.Version == prior.Version, token);
            return new(ToVersion(saved), null);
        }

        var current = await Versions(owner, id).OrderByDescending(row => row.Version).FirstOrDefaultAsync(token);
        var version = current?.Version ?? 0;
        if (version != request.ExpectedVersion) return new(null, "VERSION_MISMATCH");
        if (request.Archive && current is null) return new(null, "NOT_FOUND");
        var row = new CustomComponentRow(owner.Workspace, id, version + 1,
            request.Archive && current is not null ? current.Definition : recipe, request.Archive);
        db.Add(row);
        db.Receipts.Add(new(owner.Workspace, Guid.NewGuid(), owner.Actor, owner.Client, Operation, request.RequestId,
            fingerprint, row.Version, clock.GetUtcNow()));
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new(ToVersion(row), null);
    }

    private IQueryable<CustomComponentRow> Versions(Owner owner, Guid id) => db.Set<CustomComponentRow>().AsNoTracking()
        .Where(row => row.WorkspaceId == owner.Workspace && row.Id == id);

    private static CustomComponentVersion ToVersion(CustomComponentRow row) =>
        new(row.Id, row.Version, JsonSerializer.Deserialize<JsonElement>(row.Definition), row.Archived);
}
