using System.Collections.Immutable;
using System.Text.Json;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Resumes;
using TailorFolio.Persistence.Designs;
using TailorFolio.Persistence.Operations;
using TailorFolio.ResumeEngine.Designs;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore : IDraftRevisions
{
    private const int RevisionBundleFormat = 1;
    private const int RestorationFormat = 1;
    private const int ApprovalLength = 64;
    private static readonly JsonSerializerOptions RevisionJson = new(DesignJson) { MaxDepth = 128 };

    public async Task<RevisionReview?> ReviewAsync(Owner owner, Guid id, ReviewRevision request, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return null;
        var draft = await Drafts(owner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (draft?.DesignVersion is not { } version) return null;

        var stored = await Designs(owner, id).SingleAsync(row => row.Version == version, token);
        return (await PrepareRevisionAsync(owner, draft, stored, request.ApprovedManual, request.Paper, token)).Review;
    }

    public async Task<RevisionResult> FreezeAsync(Owner owner, Guid id, FreezeRevision request, CancellationToken token)
    {
        if (!ValidRevisionName(request.Name) || id == Guid.Empty || request.RequestId == Guid.Empty || request.ExpectedDraftVersion <= 0 ||
            request.ExpectedDesignVersion <= 0 || request.Approval is not { Length: ApprovalLength } ||
            !request.Approval.All(char.IsAsciiHexDigitUpper))
            return new(null, "INVALID_REVISION");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        // Corrections and draft/design edits hold the same owner lock through commit.
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Approve, id)) return new(null, "NOT_FOUND");
        var fingerprint = OperationReceipt.FingerprintFor(new { id, request });
        var revisions = Revisions(owner);
        var prior = await revisions.Where(row => row.RequestId == request.RequestId)
            .Select(row => new
            {
                row.RequestFingerprint,
                Summary = new RevisionSummary(row.Id, row.DraftId, row.Number, row.DraftVersion, row.DesignVersion, row.Created, row.Name)
            }).SingleOrDefaultAsync(token);
        if (prior != null) return prior.RequestFingerprint == fingerprint ? new(prior.Summary, null) : new(null, "KEY_REUSED");

        var draft = await Drafts(owner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (draft is null) return new(null, "NOT_FOUND");
        if (draft.DesignVersion is not { } version) return new(null, "DESIGN_REQUIRED");
        if (draft.Version != request.ExpectedDraftVersion || version != request.ExpectedDesignVersion)
            return new(null, "VERSION_MISMATCH");

        var design = await Designs(owner, id).SingleAsync(row => row.Version == version, token);
        var prepared = await PrepareRevisionAsync(owner, draft, design, request.ApprovedManual, request.Paper, token);
        if (prepared.Review.Error is { } error) return new(null, error);
        if (prepared.Review.Approval != request.Approval) return new(null, "REVIEW_CHANGED");
        if (prepared.Review.Recipient is not { } bundle || prepared.Dependencies is not { } dependencies)
            throw new InvalidOperationException("An approved revision requires a complete snapshot.");

        var fields = await Fields(owner, id).OrderBy(row => row.Position).ToArrayAsync(token);
        var restoration = new RevisionRestoration(RestorationFormat, draft.Application, draft.ApplicationVersion,
            Preferences(draft), fields, dependencies, request.Paper);
        var number = await revisions.Where(row => row.DraftId == id).MaxAsync(row => (int?)row.Number, token) ?? 0;
        var created = clock.GetUtcNow();
        // Match PostgreSQL timestamp precision so a replay returns the original result.
        created = created.AddTicks(-(created.Ticks % TimeSpan.TicksPerMicrosecond));
        var revision = new RevisionRow(owner.Workspace, Guid.NewGuid(), id, checked(number + 1), draft.Version, version,
            created, request.RequestId, fingerprint, JsonSerializer.Serialize(restoration, RevisionJson),
            JsonSerializer.Serialize(bundle, RevisionJson))
        { Name = NormalizeName(request.Name) };

        db.Add(revision);
        db.AddRange(IndexSources(revision, fields, prepared.RecipientFields));
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new(RevisionReference(revision), null);
    }

    private sealed record PreparedRevision(RevisionReview Review, RevisionDependencies? Dependencies, HashSet<DraftFieldId> RecipientFields);

    private async Task<PreparedRevision> PrepareRevisionAsync(Owner owner, DraftRow draft, DraftDesignRow stored,
        RevisionField[]? approvedManual, PaperSize? paper, CancellationToken token)
    {
        var reference = new DraftDesignVersion(draft.Id, draft.Version, stored.Version);
        if (paper is { } candidate && !Enum.IsDefined(candidate))
            return new(new(reference, null, [], null, "INVALID_PAPER"), null, []);
        var document = WithReviewPaper(ReadDocument(stored), paper);
        if (document.ToTree(new(owner.Workspace.ToString(), draft.Id.ToString())) is not { } tree)
            return new(new(reference, null, [], null, "INVALID_DESIGN"), null, []);
        var snapshot = await LoadDocumentAsync(owner, draft.Id, document, tree, token);
        var allowed = ApprovedFields(snapshot, approvedManual);
        if (allowed is null) return new(new(reference, null, [], null, "INVALID_MANUAL_APPROVAL"), null, []);
        var result = DocumentResolver.Preview(snapshot, allowed);
        if (result.Preview is not { } preview)
            return new(new(reference, null, [], null, result.Issue?.Code ?? "INVALID_DESIGN"), null, []);

        var components = tree.Nodes.Values.Select(node => node.Component)
            .Concat(snapshot.Design.CustomComponents.Values.SelectMany(component => component.Blocks.Select(block => block.Key)))
            .Distinct().OrderBy(key => key.Id, StringComparer.Ordinal).ThenBy(key => key.Version).ToArray();
        var themes = snapshot.Design.Themes.Keys.OrderBy(key => key.Id, StringComparer.Ordinal).ThenBy(key => key.Version).ToArray();
        var dependencies = new RevisionDependencies(components, themes);
        var bundle = new RevisionBundle(RevisionBundleFormat, preview.Recipient);
        var diagnostics = preview.Diagnostics.ToArray();
        // Other diagnostics remain visible in the review of the actual output, including intentional omissions.
        var error = diagnostics.FirstOrDefault(issue => issue.Code == "SOURCE_CHANGED")?.Code ??
            diagnostics.FirstOrDefault(issue => issue.Code is "SOURCE_UNAVAILABLE" or "INVALID_DESTINATION" or "REQUIRED_FIELD_MISSING")?.Code ??
            (preview.Recipient.Root.Children.IsEmpty ? "EMPTY_REVISION" : null);
        var manual = approvedManual?.OrderBy(field => field.Item).ThenBy(field => field.Field, StringComparer.Ordinal).ToArray() ?? [];
        var approval = error is null
            ? DesignFingerprint.Create(new { reference, bundle, dependencies, diagnostics, manual }, RevisionJson)
            : null;
        var recipientFields = preview.RecipientOrigins.Select(origin => origin.Field).OfType<DraftFieldId>().ToHashSet();
        return new(new(reference, bundle, diagnostics, approval, error), dependencies, recipientFields);
    }

    private static DraftDesignDocument WithReviewPaper(DraftDesignDocument document, PaperSize? paper) =>
        paper is { } size ? document with
        {
            PageOverrides = (document.PageOverrides ?? ImmutableDictionary<StyleToken, StyleValue>.Empty)
                .SetItem(StyleToken.Paper, new StylePaper(size))
        } : document;

    private static ImmutableHashSet<DraftFieldId>? ApprovedFields(DocumentSnapshot snapshot, RevisionField[]? requested)
    {
        if (requested is null or { Length: 0 }) return ImmutableHashSet<DraftFieldId>.Empty;
        if (requested.Length > MaxFields || requested.Any(field => field is null || field.Item == Guid.Empty || !Text(field.Field, MaxKeyLength)))
            return null;
        var allowed = requested.Select(field => new DraftFieldId(new(snapshot.Tree.Draft, field.Item.ToString()), new(field.Field)))
            .ToImmutableHashSet();
        return allowed.Count == requested.Length && allowed.IsSubsetOf(snapshot.Fields
            .Where(field => field is { Hidden: false, ManualOnly: true, Text: not null }).Select(field => field.Target))
            ? allowed : null;
    }

    private static IEnumerable<RevisionSourceRow> IndexSources(RevisionRow revision, DraftFieldRow[] fields,
        HashSet<DraftFieldId> recipient)
    {
        var draft = new DraftId(revision.WorkspaceId.ToString(), revision.DraftId.ToString());
        return fields.Where(row => row.SourceRecord.HasValue).GroupBy(row => new { row.SourceRecord, row.SourceVersion, row.Key })
            .Select(group => new RevisionSourceRow(revision.WorkspaceId, revision.Id, group.Key.SourceRecord.GetValueOrDefault(),
                group.Key.SourceVersion.GetValueOrDefault(), group.Key.Key,
                group.Any(row => recipient.Contains(new(new(draft, row.Item.ToString()), new(row.Key))))));
    }

    private static bool ValidRevisionName(string? name) =>
        name is null || (name.Length <= IDraftRevisions.MaxNameLength && !name.Any(char.IsControl));

    private static string? NormalizeName(string? name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();

    public async Task<RevisionResult> RenameAsync(Owner owner, Guid draft, Guid revision, RenameRevision request, CancellationToken token)
    {
        if (!ValidRevisionName(request.Name) || !ValidRevisionName(request.ExpectedName))
            return new(null, "INVALID_REVISION_NAME");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Approve, draft)) return new(null, "NOT_FOUND");

        var target = Revisions(owner).Where(row => row.DraftId == draft && row.Id == revision);
        var name = NormalizeName(request.Name);
        // Match the previous name so a stale tab cannot overwrite another edit.
        var changed = await target.Where(row => row.Name == request.ExpectedName)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Name, name), token);
        var summary = await target.Select(row =>
            new RevisionSummary(row.Id, row.DraftId, row.Number, row.DraftVersion, row.DesignVersion, row.Created, row.Name))
            .SingleOrDefaultAsync(token);
        if (summary is null) return new(null, "NOT_FOUND");
        if (changed == 0 && summary.Name != name) return new(null, "VERSION_MISMATCH");
        await tx.CommitAsync(token);
        return new(summary, null);
    }

    public async Task<IReadOnlyList<RevisionSummary>?> ListRevisionsAsync(Owner owner, Guid id, int? before, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read) ||
            !await Drafts(owner).AnyAsync(row => row.Id == id, token)) return null;

        var revisions = Revisions(owner).Where(row => row.DraftId == id);
        if (before is { } cursor) revisions = revisions.Where(row => row.Number < cursor);
        return await revisions.OrderByDescending(row => row.Number).Take(IDraftRevisions.PageSize)
            .Select(row => new RevisionSummary(row.Id, row.DraftId, row.Number, row.DraftVersion, row.DesignVersion, row.Created, row.Name))
            .ToArrayAsync(token);
    }

    public async Task<RevisionBundle?> ReadBundleAsync(Owner owner, Guid id, Guid revision, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return null;
        var bundle = await Revisions(owner).Where(row => row.DraftId == id && row.Id == revision)
            .Select(row => row.Bundle).SingleOrDefaultAsync(token);
        return bundle is null ? null : JsonSerializer.Deserialize<RevisionBundle>(bundle, RevisionJson);
    }

    public async Task<IReadOnlyList<RevisionImpact>?> ImpactAsync(Owner owner, Guid record, Guid? after, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token, Capability.Read)) return null;

        var sources = db.Set<RevisionSourceRow>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace && row.Record == record);
        var revisions = Revisions(owner).Where(row => sources.Any(source => source.RevisionId == row.Id));
        if (after is { } cursor) revisions = revisions.Where(row => row.Id.CompareTo(cursor) > 0);
        return await revisions.OrderBy(row => row.Id).Take(IDraftRevisions.PageSize)
            .Select(row => new RevisionImpact(
                new(row.Id, row.DraftId, row.Number, row.DraftVersion, row.DesignVersion, row.Created, row.Name),
                sources.Where(source => source.RevisionId == row.Id).OrderBy(source => source.Field).ThenBy(source => source.SourceVersion)
                    .Select(source => new RevisionSource(source.Field, source.SourceVersion, source.Recipient)).ToArray()))
            .ToArrayAsync(token);
    }

    private IQueryable<RevisionRow> Revisions(Owner owner) =>
        db.Set<RevisionRow>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace);

    private static RevisionSummary RevisionReference(RevisionRow row) =>
        new(row.Id, row.DraftId, row.Number, row.DraftVersion, row.DesignVersion, row.Created, row.Name);
}
