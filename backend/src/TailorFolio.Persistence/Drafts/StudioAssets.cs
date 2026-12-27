using System.Collections.Immutable;
using System.Text.Json;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.Persistence.Designs;
using TailorFolio.Persistence.Operations;
using TailorFolio.ResumeEngine.Catalog;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore
{
    private static readonly StudioTemplate[] StarterTemplates = BuildStarterTemplates();
    private const string ThemeAsset = "theme";
    private const string TemplateAsset = "template";
    private const string LibraryOperation = "save-design-library";
    private static readonly ImmutableHashSet<FontFaceKey> StudioFonts = [new("sans", 1), new("serif", 1)];

    public async Task<StudioLibrary?> LibraryAsync(Owner owner, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var assets = Assets(owner);
        var latest = await assets.Where(row => !assets.Any(next =>
                next.Id == row.Id && next.Kind == row.Kind && next.Version > row.Version))
            .OrderBy(row => row.Name).ThenBy(row => row.Id).ToArrayAsync(token);
        var components = db.Set<CustomComponentRow>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace);
        var latestComponents = await components.Where(row => !components.Any(next =>
                next.Id == row.Id && next.Version > row.Version))
            .OrderBy(row => row.Id).ToArrayAsync(token);
        return new(
            [.. StarterTemplates,
             .. latest.Where(row => row.Kind == TemplateAsset).Select(ToTemplate)],
            [.. latest.Where(row => row.Kind == ThemeAsset).Select(ToTheme)],
            [.. latestComponents.Select(row => new CustomComponentVersion(row.Id, row.Version,
                JsonSerializer.Deserialize<JsonElement>(row.Definition), row.Archived))],
            Palette, [.. StudioFonts.OrderBy(font => font.Id)]);
    }

    public async Task<StudioResult<StudioTheme>> SaveThemeAsync(Owner owner, Guid id, SaveStudioTheme request, CancellationToken token)
    {
        if (request.Tokens is not { Count: > 0 and <= 32 }) return new(null, "INVALID_THEME");
        var draft = new DraftId(owner.Workspace.ToString(), id.ToString());
        var key = new ThemeKey(id.ToString(), 1);
        var tree = InitialDesign(draft, [], new()).ToTree(draft)! with { Theme = key };
        var issue = DesignResolver.Resolve(tree,
            new() { Fonts = StudioFonts, Themes = ImmutableDictionary<ThemeKey, ThemeVersion>.Empty.Add(key, new(null, request.Tokens)) }).Issue;
        if (issue is not null) return new(null, issue.Code);
        var result = await WriteAssetAsync(owner, ThemeAsset, id, request.RequestId, request.ExpectedVersion, request.Name,
            new { id, request }, _ => Task.FromResult(new StudioResult<string>(JsonSerializer.Serialize(new ThemeVersion(null, request.Tokens), DesignJson), null)), token);
        return result.Value is { } saved ? new(ToTheme(saved), null) : new(null, result.Error);
    }

    public async Task<StudioResult<StudioTemplate>> SaveTemplateAsync(Owner owner, Guid draft, Guid id, SaveStudioTemplate request,
        CancellationToken token)
    {
        var result = await WriteAssetAsync(owner, TemplateAsset, id, request.RequestId, request.ExpectedVersion,
            request.Name, new { draft, id, request }, async ct =>
            {
                var active = await Drafts(owner).SingleOrDefaultAsync(row => row.Id == draft, ct);
                if (active is null) return new(null, "NOT_FOUND");
                if (active.Version != request.ExpectedDraftVersion) return new(null, "VERSION_MISMATCH");
                var tree = request.Design?.ToTree(new(owner.Workspace.ToString(), draft.ToString()));
                if (tree is null) return new(null, "INVALID_DESIGN");
                var (inputs, _) = await DesignInputsAsync(owner, draft, tree, ct);
                var portable = TemplateExporter.Export(tree, inputs, new()
                {
                    Components = inputs.CustomComponents.Keys.ToImmutableHashSet(),
                    Fonts = inputs.Fonts,
                    Themes = inputs.Themes.Keys.ToImmutableHashSet()
                });
                return portable.Recipe is { } recipe
                    ? new(JsonSerializer.Serialize(recipe, DesignJson), null)
                    : new(null, portable.Issue?.Code ?? "INVALID_TEMPLATE");
            }, token);
        return result.Value is { } saved ? new(ToTemplate(saved), null) : new(null, result.Error);
    }

    private async Task<StudioResult<StudioAssetRow>> WriteAssetAsync<T>(Owner owner, string kind, Guid id,
        Guid requestId, int expectedVersion, string name, T request, Func<CancellationToken, Task<StudioResult<string>>> getBody,
        CancellationToken token)
    {
        if (id == Guid.Empty || requestId == Guid.Empty || expectedVersion is < 0 or int.MaxValue ||
            !Text(name, MaxTitleLength) || name.Any(char.IsControl)) return new(null, "INVALID_LIBRARY_ASSET");
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");

        var versions = Assets(owner).Where(row => row.Kind == kind && row.Id == id);
        var fingerprint = DesignFingerprint.Create(request);
        var prior = await db.Receipts.AsNoTracking().SingleOrDefaultAsync(row => row.WorkspaceId == owner.Workspace &&
            row.Actor == owner.Actor && row.Client == owner.Client && row.Operation == LibraryOperation && row.Key == requestId, token);
        if (prior is not null)
            return prior.Fingerprint == fingerprint ? new(await versions.SingleAsync(row => row.Version == prior.Version, token), null)
                : new(null, "KEY_REUSED");

        var version = await versions.MaxAsync(row => (int?)row.Version, token) ?? 0;
        if (version != expectedVersion) return new(null, "VERSION_MISMATCH");
        var body = await getBody(token);
        if (body.Value is not { } content) return new(null, body.Error);
        var saved = new StudioAssetRow(owner.Workspace, id, kind, version + 1, name.Trim(), content);
        db.Add(saved);
        db.Receipts.Add(new(owner.Workspace, Guid.NewGuid(), owner.Actor, owner.Client, LibraryOperation, requestId,
            fingerprint, saved.Version, clock.GetUtcNow()));
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new(saved, null);
    }

    private IQueryable<StudioAssetRow> Assets(Owner owner) =>
        db.Set<StudioAssetRow>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace);

    private async Task<ImmutableDictionary<ThemeKey, ThemeVersion>> StudioThemesAsync(Owner owner, IEnumerable<ThemeKey> keys,
        CancellationToken token)
    {
        var requested = keys.Where(key => Guid.TryParseExact(key.Id, "D", out _)).Distinct().ToHashSet();
        if (requested.Count == 0) return ImmutableDictionary<ThemeKey, ThemeVersion>.Empty;
        var ids = requested.Select(key => Guid.Parse(key.Id)).Distinct().ToArray();
        var versions = requested.Select(key => key.Version).Distinct().ToArray();
        var rows = await Assets(owner).Where(row => row.Kind == ThemeAsset && ids.Contains(row.Id) && versions.Contains(row.Version))
            .ToArrayAsync(token);
        return rows.Select(row => (Key: new ThemeKey(row.Id.ToString(), row.Version), Value: ReadTheme(row)))
            .Where(pair => requested.Contains(pair.Key)).ToImmutableDictionary(pair => pair.Key, pair => pair.Value);
    }

    private async Task<TemplateRecipe?> StudioTemplateAsync(Owner owner, StudioVersion version, CancellationToken token)
    {
        if (version.Version <= 0 || string.IsNullOrWhiteSpace(version.Id)) return null;
        var preset = TemplatePresets.All.FirstOrDefault(preset => preset.Id == version.Id);
        if (preset is not null) return preset.Version == version.Version ? preset.Recipe : null;
        var row = await FindTemplateAssetAsync(owner, version, token);
        return row is null ? null : JsonSerializer.Deserialize<TemplateRecipe>(row.Body, DesignJson);
    }

    private Task<StudioAssetRow?> FindTemplateAssetAsync(Owner owner, StudioVersion version, CancellationToken token) =>
        Guid.TryParseExact(version.Id, "D", out var id)
            ? Assets(owner).SingleOrDefaultAsync(row => row.Kind == TemplateAsset && row.Id == id && row.Version == version.Version, token)
            : Task.FromResult<StudioAssetRow?>(null);

    private static StudioTemplate ToTemplate(StudioAssetRow row) => new(row.Id.ToString(), row.Version, row.Name)
    {
        Saved = true,
        HasSuggestedTheme = JsonSerializer.Deserialize<TemplateRecipe>(row.Body, DesignJson)?.SuggestedTheme is not null
    };
    private static StudioTheme ToTheme(StudioAssetRow row) => new(row.Id.ToString(), row.Version, row.Name, ReadTheme(row).Tokens);
    private static ThemeVersion ReadTheme(StudioAssetRow row) => JsonSerializer.Deserialize<ThemeVersion>(row.Body, DesignJson)
        ?? throw new InvalidOperationException("Stored theme is unavailable.");

    private static readonly StudioRecord[] Palette = [.. RecordComponents.Keys.OrderBy(key => key.Id).ThenBy(key => key.Version)
        .Select(key => RecordComponents.Find(key)!).Select(record => new StudioRecord(record.Kind, record.Id, Primitives(record.Kind))
        {
            ComponentVersion = record.Version,
            Name = record.Name,
            StyleScopeLabel = record.StyleScopeLabel,
            Variants = [.. record.Variants.Select(variant => new StudioVariant(variant.Id, variant.Label)
            {
                HasRule = (variant.Presentation ?? record.Presentation) is BlockPresentation.Timeline or BlockPresentation.RuledBlock
            })]
        })];

    private static StudioPrimitive[] Primitives(RecordKind kind) => [.. BuiltIns.PrimitiveKeys
        .OrderBy(key => key.Id).Select(key => new StudioPrimitive(key.Id, key.Version,
            [.. BuiltIns.FindSlots(key)!.Select(slot => new StudioSlot(slot.Name, slot.Required,
                [.. BuiltIns.BindableFields(kind, slot.Kind).Select(field => new StudioBinding(field,
                    slot.Kind != ComponentSlotKind.Link && ProfileRules.AllowsDraftWording(kind, field, false)))]))]))
        .Where(block => block.Slots.Length == 0 ||
            block.Slots.Any(slot => slot.Choices.Length > 0) && block.Slots.All(slot => !slot.Required || slot.Choices.Length > 0))];
}
