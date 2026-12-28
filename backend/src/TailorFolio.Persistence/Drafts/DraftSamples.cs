using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore
{
    // The original sample rows serve as the receipt, even after the owner edits them.
    private static readonly string SampleFingerprint = OperationReceipt.FingerprintFor(new { SampleResumes = 1 });

    public async Task<SampleResumesResult> SeedSamplesAsync(Owner owner, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");
        var drafts = Drafts(owner);
        var existing = await drafts.Where(draft => draft.RequestFingerprint == SampleFingerprint)
            .OrderBy(draft => draft.Title).ToListAsync(token);
        if (existing.Count > 0) return new(existing.Select(Summary).ToArray(), null);

        if (await drafts.AnyAsync(token) ||
            await db.Set<ProfileRecord>().AnyAsync(record => record.WorkspaceId == owner.Workspace, token))
            return new(null, "WORKSPACE_NOT_EMPTY");

        var at = clock.GetUtcNow();
        var records = SampleProfileSeed.Create();
        var about = records.Single(record => record.Kind == RecordKind.About);

        foreach (var record in records)
        {
            db.Add(new ProfileRecord(owner.Workspace, record.Id, record.Kind, record.ParentId));
            ProfileStore.AddRevision(db, owner, record, at);
        }

        var selections = records.Select(record => new DraftSelection(record.Id, 1,
            record.Fields.Select(field => field.Key).ToArray())).ToArray();
        var samples = SampleResumeSeed.Create().Select(sample => AddSample(sample.Title, sample.Summary)).ToArray();
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new(samples.Select(Summary).ToArray(), null);

        DraftRow AddSample(string title, string summary)
        {
            var request = new CreateDraft(Guid.NewGuid(), title, null, selections, []);
            var draft = new DraftRow(owner.Workspace, request.RequestId, 1, title, null, null, null, null, at, SampleFingerprint);
            db.Add(draft);
            db.AddRange(CreateFields(draft, request).Select(field => field.SourceRecord == about.Id && field.Key == "summary"
                ? field with { Replacement = summary } : field));
            return draft;
        }
    }
}
