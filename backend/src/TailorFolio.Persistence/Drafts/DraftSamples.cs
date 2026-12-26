using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Profiles;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore
{
    // The original sample rows serve as the receipt, even after the owner edits them.
    private static readonly string SampleFingerprint = Fingerprint(new { SampleResumes = 1 });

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
        var about = Profile(RecordKind.About, ("displayName", "Mira Rao"),
            ("headline", "Software Engineer"), ("summary", "I build internal tools for finance and operations teams."));
        ProfileEdit[] records = [about,
            Profile(RecordKind.Employment, ("employer", "Example Ledger"), ("title", "Software Engineer"),
                ("start", "2022-04"), ("ongoing", "true"), ("overview", "Built tools that reduced manual reconciliation work.")),
            Profile(RecordKind.Project, ("name", "Ledger Toolkit"),
                ("overview", "Built a typed C# toolkit for validating ledger imports."), ("technologies", "C#, PostgreSQL")),
            Profile(RecordKind.Project, ("name", "Operations Dashboard"),
                ("overview", "Created a dashboard for reviewers to track reconciliation exceptions.")),
            Profile(RecordKind.Skill, ("label", "C#"), ("example", "Developed typed libraries for accounting workflows.")),
            Profile(RecordKind.Education, ("institution", "Example Institute"),
                ("credential", "BSc Computer Science"), ("end", "2021"))];

        foreach (var record in records)
        {
            db.Add(new ProfileRecord(owner.Workspace, record.Id, record.Kind, record.ParentId));
            ProfileStore.AddRevision(db, owner, record, at);
        }

        var selections = records.Select(record => new DraftSelection(record.Id, 1,
            record.Fields.Select(field => field.Key).ToArray())).ToArray();
        DraftRow[] samples = [
            AddSample(".NET SDK Developer", "I build typed .NET libraries for accounting workflows."),
            AddSample("FinTech Systems Architect", "I design internal tools for finance and operations teams.")];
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

    private static ProfileEdit Profile(RecordKind kind, params (string Key, string Value)[] values)
    {
        var fields = values.Select(field => new ProfileField(field.Key, field.Value, Visibility.Eligible)).ToArray();
        if (!ProfileRules.Valid(kind, fields)) throw new InvalidOperationException("Invalid sample profile data.");
        return new(Guid.NewGuid(), Guid.NewGuid(), 0, kind, fields);
    }
}
