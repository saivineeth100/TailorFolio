using System.Collections.Immutable;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Profiles;
using TailorFolio.Contracts.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Drafts;
using TailorFolio.ResumeEngine.Designs;
using TailorFolio.ResumeEngine.Documents;
using ResolvedPreview = TailorFolio.ResumeEngine.Documents.DocumentPreview;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class DesignPersistence(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter<RecordKind>(), new JsonStringEnumConverter<Visibility>() }
    };
    private readonly Operations accounts = new(host);

    [Fact]
    public async Task VersionedDesignReopensAndForksWithItsLookupCaptionsAndLocks()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}";
        var (draft, item) = await CreateProjectAsync(client, path);
        var draftPath = $"{path}/resumes/{draft.Id}";
        var savedLock = await PostAsync<DraftReference>(client, $"{draftPath}/commands",
            new EditDraft(Guid.NewGuid(), draft.Version, [new("lock", item, "overview")]));
        var original = Document(item, "project-record", 1);
        var firstRequest = new SaveDraftDesign(Guid.NewGuid(), savedLock.Version, original);
        var first = await PostAsync<DraftDesignVersion>(client, $"{draftPath}/design", firstRequest);
        Assert.Equal(new(draft.Id, 3, 1), first);
        var snapshot = await GetAsync<DraftDesignSnapshot>(client, $"{draftPath}/design");
        Assert.Equal("spare", Assert.Single(snapshot.Design.Unplaced));
        var scope = Assert.Single(snapshot.Design.Nodes, entry => entry.Id == "scope");
        Assert.Equal(new StyleColor("#165A54"), scope.Overrides?[StyleToken.HeadingColor]);
        Assert.Equal(DesignSlot.Body, Assert.Single(snapshot.Design.Nodes.Single(entry => entry.Id == "page").Children).Slot);
        Assert.True(Assert.Single(snapshot.Design.Captions).Locked);

        // Competing writes use distinct connections and the same expected version.
        await using var leftDb = accounts.Independent();
        await using var rightDb = accounts.Independent();
        var left = new DraftStore(leftDb, TimeProvider.System);
        var right = new DraftStore(rightDb, TimeProvider.System);
        var alternate = original with { Captions = [new("spare-project", "overview", "Alternate caption")] };
        var changes = await Task.WhenAll(left.SaveDesignAsync(owner, draft.Id, new(Guid.NewGuid(), first.DraftVersion, original), Token),
            right.SaveDesignAsync(owner, draft.Id, new(Guid.NewGuid(), first.DraftVersion, alternate), Token));
        var next = Assert.IsType<DraftDesignVersion>(Assert.Single(changes, result => result.Error is null).Saved);
        Assert.Equal(new(draft.Id, 4, 2), next);
        Assert.Equal("VERSION_MISMATCH", Assert.Single(changes, result => result.Saved is null).Error);
        Assert.Equal(first, await PostAsync<DraftDesignVersion>(client, $"{draftPath}/design", firstRequest));

        var cyclic = original with
        {
            Nodes = [.. original.Nodes.Select(entry => entry.Id == "body" ? entry with { Children = [new("body")] } : entry)]
        };
        await StatusAsync(client, $"{draftPath}/design", new SaveDraftDesign(Guid.NewGuid(), next.DraftVersion, cyclic),
            HttpStatusCode.UnprocessableEntity);
        var active = await GetAsync<DraftDesignSnapshot>(client, $"{draftPath}/design");
        Assert.Equal(next, active.Reference);

        var fork = await PostAsync<DraftReference>(client, $"{draftPath}/fork",
            new ForkDraft(Guid.NewGuid(), "Design fork", next.DraftVersion));
        var copy = await GetAsync<DraftDesignSnapshot>(client, $"{path}/resumes/{fork.Id}/design");
        var fields = await GetAsync<DraftSnapshot>(client, $"{path}/resumes/{fork.Id}");
        var copiedItem = Guid.Parse(Assert.Single(fields.Fields).Target.Item.Value);
        Assert.True(Assert.Single(fields.Fields).Locked);
        Assert.NotEqual(item, copiedItem);
        Assert.Equal(new(fork.Id, 1, 1), copy.Reference);
        Assert.Empty(active.Design.Nodes.Select(entry => entry.Id).Intersect(copy.Design.Nodes.Select(entry => entry.Id)));
        Assert.All(copy.Design.Nodes.Where(entry => entry.Item.HasValue), entry => Assert.Equal(copiedItem, entry.Item));
        Assert.Equal(scope.Overrides?[StyleToken.HeadingColor],
            Assert.Single(copy.Design.Nodes, entry => entry.Component == "theme-provider").Overrides?[StyleToken.HeadingColor]);
        var spare = Assert.Single(copy.Design.Nodes, entry => entry.Id == Assert.Single(copy.Design.Unplaced));
        var caption = Assert.Single(copy.Design.Captions);
        Assert.Equal(spare.Placement, caption.Placement);
        Assert.Equal(Assert.Single(active.Design.Captions) with { Placement = caption.Placement }, caption);
        Assert.NotEqual("spare-project", caption.Placement);

        Assert.Equal(0, await leftDb.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM "DraftPlacements" WHERE "DraftId" = {draft.Id}
            """).SingleAsync(Token));
        await using var tx = await leftDb.Database.BeginTransactionAsync(Token);
        await leftDb.SetOwnerAsync(owner.Actor, Token);
        var rows = await leftDb.Database.SqlQuery<PlacementProbe>($"""
            SELECT "Placement", "Item", "Active" FROM "DraftPlacements"
            WHERE "DraftId" = {fork.Id} AND "DesignVersion" = 1
            """).ToArrayAsync(Token);
        Assert.Equal(2, rows.Length);
        Assert.All(rows, row => Assert.Equal(copiedItem, row.Item));
        Assert.False(Assert.Single(rows, row => row.Placement == caption.Placement).Active);
        Assert.Equal(2, await leftDb.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM "DraftDesignVersions" WHERE "DraftId" = {draft.Id}
            """).SingleAsync(Token));
        Assert.Equal(4, await leftDb.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM "DraftPlacements" WHERE "DraftId" = {draft.Id}
            """).SingleAsync(Token));
    }

    [Fact]
    public async Task StudioReusesAThemeAndTemplateWithoutCarryingTheSourceDraftContent()
    {
        using var ownerClient = Accounts.Client(host);
        using var otherClient = Accounts.Client(host);
        var owner = await accounts.Register(ownerClient);
        var other = await accounts.Register(otherClient);
        var path = $"/v1/workspaces/{owner.Workspace}";
        var studio = $"{path}/design-studio";
        var (draft, item) = await CreateProjectAsync(ownerClient, path, "First project overview");
        var firstPath = $"{studio}/drafts/{draft.Id}";
        var first = await GetAsync<StudioDraft>(ownerClient, firstPath);
        Assert.Equal(0, first.Reference.Version);

        var themeId = Guid.NewGuid();
        var tokens = ImmutableDictionary<StyleToken, StyleValue>.Empty.Add(StyleToken.Accent, new StyleColor("#164E70"));
        var theme = await PostAsync<StudioTheme>(ownerClient, $"{studio}/themes/{themeId}",
            new SaveStudioTheme(Guid.NewGuid(), 0, "Company colors", tokens));
        var componentId = Guid.NewGuid();
        var customPath = $"{path}/designs/{componentId}/versions";
        var component = await PostAsync<CustomComponentVersion>(ownerClient, customPath,
            new SaveComponentVersion(Guid.NewGuid(), 0, Recipe("Project highlight")));
        var design = first.Design with
        {
            Theme = new(theme.Id, theme.Version),
            Nodes = [.. first.Design.Nodes.Select(node => node.Item == item
                ? node with { Component = component.Id.ToString(), ComponentVersion = component.Version }
                : node)],
            Captions = [new(first.Design.Nodes.Single(node => node.Item == item).Placement!, "overview", "First draft caption")]
        };
        var candidate = await PostAsync<ResolvedPreview>(ownerClient, $"{firstPath}/preview", new StudioCandidate(draft.Version, design));
        Assert.Contains("First draft caption", JsonSerializer.Serialize(candidate.Owner, Web));
        var save = await PostAsync<DraftDesignVersion>(ownerClient, $"{path}/resumes/{draft.Id}/design",
            new SaveDraftDesign(Guid.NewGuid(), draft.Version, design));
        await StatusAsync(ownerClient, $"{firstPath}/preview", new StudioCandidate(draft.Version, design), HttpStatusCode.PreconditionFailed);

        var templateId = Guid.NewGuid();
        var templateRequest = new SaveStudioTemplate(Guid.NewGuid(), 0, "Project layout", save.DraftVersion, design);
        var template = await PostAsync<StudioTemplate>(ownerClient, $"{firstPath}/templates/{templateId}", templateRequest);
        Assert.Equal(template, await PostAsync<StudioTemplate>(ownerClient, $"{firstPath}/templates/{templateId}", templateRequest));
        var library = await GetAsync<StudioLibrary>(ownerClient, $"{studio}/library");
        Assert.Contains(library.Templates, entry => entry.Id == template.Id);
        var employment = Assert.Single(library.Records, record => record.Kind == RecordKind.Employment);
        Assert.Equal(["standard", "compact", "timeline"], employment.Variants.Select(variant => variant.Id));
        var projects = Assert.Single(library.Records, record => record.Kind == RecordKind.Project);
        Assert.DoesNotContain(projects.Variants, variant => variant.Id == "timeline");
        Assert.Single(library.Themes, entry => entry.Id == theme.Id);

        var (second, secondItem) = await CreateProjectAsync(ownerClient, path, "Second project overview", includeOpening: true);
        var secondPath = $"{studio}/drafts/{second.Id}";
        var target = await GetAsync<StudioDraft>(ownerClient, secondPath);
        var applied = await PostAsync<StudioLayout>(ownerClient, $"{secondPath}/layout",
            new ApplyStudioTemplate(second.Version, target.Design, new(template.Id, template.Version), true));
        Assert.Equal(new ThemeKey(theme.Id, theme.Version), applied.Design.Theme);
        Assert.Empty(applied.Design.Captions);
        Assert.DoesNotContain(applied.Design.Nodes, node => node.Item == item);
        Assert.Contains(applied.Design.Nodes, node => node.Item == secondItem && node.Component == component.Id.ToString());
        var unplaced = Assert.Single(applied.Design.Unplaced);
        Assert.Contains(applied.Review, review => review.Node == unplaced && review.Reason == "NeedsPlacement");
        var appliedPreview = await PostAsync<ResolvedPreview>(ownerClient, $"{secondPath}/preview", new StudioCandidate(second.Version, applied.Design));
        var text = JsonSerializer.Serialize(appliedPreview.Owner, Web);
        Assert.Contains("Second project overview", text);
        Assert.DoesNotContain("First draft caption", text);
        Assert.DoesNotContain("First project overview", text);
        Assert.DoesNotContain("Draft-only opening", text);

        var archived = await PostAsync<CustomComponentVersion>(ownerClient, customPath,
            new SaveComponentVersion(Guid.NewGuid(), component.Version, component.Definition) { Archive = true });
        Assert.True(archived.Archived);
        Assert.DoesNotContain((await GetAsync<ComponentList>(ownerClient, "/v1/designs?kind=component")).Items,
            entry => entry.Id == component.Id.ToString());
        var reopened = await GetAsync<DraftDocumentPreview>(ownerClient, $"{path}/resumes/{draft.Id}/design/preview");
        Assert.NotNull(reopened.Resolution.Preview);
        await StatusAsync(ownerClient, $"{path}/resumes/{second.Id}/design",
            new SaveDraftDesign(Guid.NewGuid(), second.Version, applied.Design), HttpStatusCode.UnprocessableEntity);
        Assert.True(Assert.Single((await GetAsync<StudioLibrary>(ownerClient, $"{studio}/library")).Components).Archived);

        var otherLibrary = await GetAsync<StudioLibrary>(otherClient, $"/v1/workspaces/{other.Workspace}/design-studio/library");
        Assert.Empty(otherLibrary.Themes);
        Assert.Empty(otherLibrary.Components);
        Assert.DoesNotContain(otherLibrary.Templates, entry => entry.Id == template.Id);
        using var denied = await otherClient.GetAsync(firstPath, Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
    }

    [Fact]
    public async Task StarterLayoutsShareSampleContentAndOnlyChangeTheDraftAfterSave()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}";
        var studio = $"{path}/design-studio";
        var (draft, item) = await CreateProjectAsync(client, path, "Private project overview");
        var draftPath = $"{studio}/drafts/{draft.Id}";
        var library = await GetAsync<StudioLibrary>(client, $"{studio}/library");
        Assert.Equal(TemplatePresets.All.Select(preset => preset.Id), library.Templates.Select(entry => entry.Id));

        static IEnumerable<SemanticElement> Elements(SemanticElement root) =>
            new[] { root }.Concat(root.Children.SelectMany(Elements));

        var samples = library.Templates.Select(entry =>
            Elements(Assert.IsType<DocumentContent>(entry.Sample).Root).ToArray()).ToArray();
        var text = samples[0].Where(node => node.Text is not null).Select(node => node.Text).Order().ToArray();
        Assert.Contains("Jordan Lee", text);
        Assert.DoesNotContain("Private project overview", text);
        // Specialized layouts intentionally omit some sample sections.
        foreach (var (preset, nodes) in TemplatePresets.All.Zip(samples))
        {
            var kinds = preset.Recipe.Regions.SelectMany(region => region.Sections).Select(section => section.Kind).ToHashSet();
            var shown = nodes.Where(node => node.Text is not null).Select(node => node.Text).Order().ToArray();
            Assert.Contains("Jordan Lee", shown);
            Assert.Contains("Harbor Studio", shown);
            Assert.Equal(kinds.Contains(RecordKind.Project), shown.Contains("Inventory Dashboard"));
            Assert.Equal(kinds.Contains(RecordKind.Skill), shown.Contains("Process mapping"));
            Assert.Equal(kinds.Contains(RecordKind.Certification), shown.Contains("Bay Learning"));
            if (kinds.IsSupersetOf([RecordKind.Project, RecordKind.Skill, RecordKind.Certification]))
                Assert.Equal(text, shown);
            else
                Assert.All(shown, value => Assert.Contains(value, text));
        }
        Assert.DoesNotContain(samples[0], node => node.Role == SemanticRole.Columns);
        Assert.Contains(samples[1], node => node.Role == SemanticRole.Columns);
        Assert.Contains(samples[2], node => node.Role == SemanticRole.Sidebar && node.Weight == 1);

        var template = library.Templates.Last();
        var current = await GetAsync<StudioDraft>(client, draftPath);
        var key = new StudioVersion(template.Id, template.Version);
        var trial = await PostAsync<StudioLayout>(client, $"{draftPath}/layout",
            new ApplyStudioTemplate(draft.Version, current.Design, key, false));
        Assert.Equal(key, trial.Design.Template);
        Assert.Contains(trial.Design.Nodes, node => node.Item == item);
        var preview = await PostAsync<ResolvedPreview>(client, $"{draftPath}/preview",
            new StudioCandidate(draft.Version, trial.Design));
        Assert.Contains("Private project overview", JsonSerializer.Serialize(preview.Owner, Web));
        var afterTrial = await GetAsync<StudioDraft>(client, draftPath);
        Assert.Equal(current.Reference, afterTrial.Reference);
        Assert.Null(afterTrial.Design.Template);

        await PostAsync<DraftDesignVersion>(client, $"{path}/resumes/{draft.Id}/design",
            new SaveDraftDesign(Guid.NewGuid(), draft.Version, trial.Design));
        Assert.Equal(key, (await GetAsync<StudioDraft>(client, draftPath)).Design.Template);
    }

    [Fact]
    public async Task ReadsPrivateDraftCoversBeforeAndAfterSavingALayout()
    {
        using var client = Accounts.Client(host);
        using var stranger = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var other = await accounts.Register(stranger);
        var path = $"/v1/workspaces/{owner.Workspace}";
        var (draft, _) = await CreateProjectAsync(client, path, "Synthetic cover marker");
        var studio = $"{path}/design-studio";
        var design = $"{path}/resumes/{draft.Id}/design";
        var initial = await GetAsync<DraftCover>(client, $"{design}/cover");
        Assert.Equal(draft.Version, initial.Version);
        Assert.Contains("Synthetic cover marker", JsonSerializer.Serialize(initial.Document, Web));
        Assert.Null(initial.Layout);

        var stored = await GetAsync<StudioDraft>(client, $"{studio}/drafts/{draft.Id}");
        var template = TemplatePresets.All.Last();
        var layout = await PostAsync<StudioLayout>(client, $"{studio}/drafts/{draft.Id}/layout",
            new ApplyStudioTemplate(draft.Version, stored.Design, new(template.Id, template.Version), false));
        var saved = await PostAsync<DraftDesignVersion>(client, design,
            new SaveDraftDesign(Guid.NewGuid(), draft.Version, layout.Design));
        using var response = await client.GetAsync($"{design}/cover", Token);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var cover = Assert.IsType<DraftCover>(await response.Content.ReadFromJsonAsync<DraftCover>(Web, Token));
        Assert.Equal(template.Name, cover.Layout);
        Assert.Equal(saved.DraftVersion, cover.Version);
        Assert.Contains("Synthetic cover marker", JsonSerializer.Serialize(cover.Document, Web));
        Assert.Empty(Assert.IsType<DocumentContent>(cover.Document).Destinations);

        using var denied = await stranger.GetAsync($"{design}/cover", Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var missing = await stranger.GetAsync($"/v1/workspaces/{other.Workspace}/resumes/{draft.Id}/design/cover", Token);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task SavesAndReopensSectionDefaultsSeparatelyFromABlockOverride()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}";
        var (draft, item) = await CreateProjectAsync(client, path);
        var studioPath = $"{path}/design-studio/drafts/{draft.Id}";
        var savePath = $"{path}/resumes/{draft.Id}/design";
        var snapshot = await GetAsync<StudioDraft>(client, studioPath);
        var project = Assert.Single(snapshot.Design.Nodes, entry => entry.Item == item);
        var section = Assert.Single(snapshot.Design.Nodes, entry => entry.Children.Any(child => child.Node == project.Id));
        var style = new RecordStyleDefault(new(project.Component, project.ComponentVersion), "inline-links");
        DraftDesignDocument Style(RecordStyleDefault choice, string? variant) => snapshot.Design with
        {
            Nodes = [.. snapshot.Design.Nodes.Select(node => node.Id == section.Id ? node with { SectionDefault = choice }
                : node.Id == project.Id ? node with { Variant = variant } : node)]
        };
        var invalid = new SaveDraftDesign(Guid.NewGuid(), draft.Version, Style(style with { Variant = "tags" }, null));
        await StatusAsync(client, savePath, invalid, HttpStatusCode.UnprocessableEntity);

        var saved = await PostAsync<DraftDesignVersion>(client, savePath,
            new SaveDraftDesign(Guid.NewGuid(), draft.Version, Style(style, "standard")));
        var reopened = await GetAsync<StudioDraft>(client, studioPath);
        Assert.Equal(style, reopened.Design.Nodes.Single(node => node.Id == section.Id).SectionDefault);
        Assert.Equal("standard", reopened.Design.Nodes.Single(node => node.Id == project.Id).Variant);
        var preview = await PostAsync<ResolvedPreview>(client, $"{studioPath}/preview",
            new StudioCandidate(saved.DraftVersion, Style(style, null)));
        Assert.Contains("\"variant\":\"inline-links\"", JsonSerializer.Serialize(preview.Owner, Web));
    }

    [Fact]
    public async Task CustomVersionsStayPinnedAndTheCatalogIsWorkspaceScoped()
    {
        using var client = Accounts.Client(host);
        using var stranger = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var other = await accounts.Register(stranger);
        var ownPath = $"/v1/workspaces/{owner.Workspace}";
        var otherPath = $"/v1/workspaces/{other.Workspace}";
        var id = Guid.NewGuid();
        var path = $"{ownPath}/designs/{id}/versions";
        var firstRequest = new SaveComponentVersion(Guid.NewGuid(), 0, Recipe("First version"));
        var first = await PostAsync<CustomComponentVersion>(client, path, firstRequest);
        var secondRequest = new SaveComponentVersion(Guid.NewGuid(), 1, Recipe("Second version"));
        var second = await PostAsync<CustomComponentVersion>(client, path, secondRequest);
        Assert.Equal(2, second.Version);
        var reordered = JsonSerializer.Deserialize<JsonElement>("""
            {"blocks":[{"slots":{"text":{"editable":true,"field":"overview"}},"version":1,"id":"text"}],
             "recordKind":"project","name":"First version","schemaVersion":1}
            """);
        var replay = await PostAsync<CustomComponentVersion>(client, path, firstRequest with { Definition = reordered });
        Assert.Equal(1, replay.Version);
        Assert.Equal("First version", (await GetAsync<CustomComponentVersion>(client, $"{path}/1")).Definition.GetProperty("name").GetString());
        await StatusAsync(client, path, firstRequest with { RequestId = Guid.NewGuid() }, HttpStatusCode.PreconditionFailed);
        await StatusAsync(client, path, secondRequest with { Definition = Recipe("Different request") }, HttpStatusCode.Conflict);
        var invalid = JsonSerializer.Deserialize<JsonElement>("""{"schemaVersion":1,"name":"x","recordKind":"project","blocks":[],"privateUrl":"x"}""");
        await StatusAsync(client, path, new SaveComponentVersion(Guid.NewGuid(), 2, invalid), HttpStatusCode.UnprocessableEntity);
        using var denied = await stranger.GetAsync($"{path}/1", Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);

        var ownList = await GetAsync<ComponentList>(client, "/v1/designs?kind=component");
        var own = Assert.Single(ownList.Items, entry => entry.Id == id.ToString());
        Assert.Equal("custom", own.Origin);
        Assert.Equal(2, own.Version);
        Assert.NotNull(own.Definition);
        Assert.DoesNotContain((await GetAsync<ComponentList>(stranger, "/v1/designs?kind=component")).Items,
            entry => entry.Id == id.ToString());

        var (draft, item) = await CreateProjectAsync(client, ownPath);
        var draftPath = $"{ownPath}/resumes/{draft.Id}/design";
        var document = Document(item, first.Id.ToString(), first.Version);
        var saved = await PostAsync<DraftDesignVersion>(client, draftPath, new SaveDraftDesign(Guid.NewGuid(), draft.Version, document));
        var reopened = await GetAsync<DraftDesignSnapshot>(client, draftPath);
        Assert.Equal(saved, reopened.Reference);
        Assert.All(reopened.Design.Nodes.Where(entry => entry.Item == item), entry => Assert.Equal(1, entry.ComponentVersion));

        var (foreign, foreignItem) = await CreateProjectAsync(stranger, otherPath);
        var foreignPath = $"{otherPath}/resumes/{foreign.Id}/design";
        await StatusAsync(stranger, foreignPath,
            new SaveDraftDesign(Guid.NewGuid(), foreign.Version, Document(foreignItem, first.Id.ToString(), first.Version)),
            HttpStatusCode.UnprocessableEntity);
        using var absent = await stranger.GetAsync(foreignPath, Token);
        Assert.Equal(HttpStatusCode.NotFound, absent.StatusCode);
    }

    private static JsonElement Recipe(string name) => JsonSerializer.SerializeToElement(new
    {
        schemaVersion = 1,
        name,
        recordKind = "project",
        blocks = new[] { new { id = "text", version = 1, slots = new { text = new { field = "overview", editable = true } } } }
    });

    private static DraftDesignDocument Document(Guid item, string component, int version) => new(1, "root",
        [new("root", "document", 1, [new("page")]), new("page", "page-layout", 1, [new("body")]),
         new("body", "stack", 1, [new("scope")]), new("scope", "theme-provider", 1, [new("project")])
         {
             Overrides = ImmutableDictionary<StyleToken, StyleValue>.Empty.Add(StyleToken.HeadingColor, new StyleColor("#165A54"))
         },
         new("project", component, version, []) { Item = item, Placement = "main-project" },
         new("spare", component, version, []) { Item = item, Placement = "spare-project" }],
        ["spare"])
    {
        Captions = [new("spare-project", "overview", "Project caption", Hidden: true, Locked: true)]
    };

    private static async Task<(DraftReference Draft, Guid Item)> CreateProjectAsync(HttpClient client, string path,
        string overview = "Synthetic project", bool includeOpening = false)
    {
        var record = Guid.NewGuid();
        await PostAsync<SavedProfile>(client, $"{path}/profile", new ProfileEdit(Guid.NewGuid(), record, 0,
            RecordKind.Project, [new("overview", overview, Visibility.Eligible)]));
        var draft = await PostAsync<DraftReference>(client, $"{path}/resumes",
            new CreateDraft(Guid.NewGuid(), "Design test", null, [new(record, 1, ["overview"])],
                includeOpening ? ["Draft-only opening"] : []));
        var stored = await GetAsync<DraftSnapshot>(client, $"{path}/resumes/{draft.Id}");
        return (draft, Guid.Parse(Assert.Single(stored.Fields, field => field.Source is not null).Target.Item.Value));
    }

    private static async Task<T> PostAsync<T>(HttpClient client, string path, object input)
    {
        using var response = await client.PostAsJsonAsync(path, input, Web, Token);
        response.EnsureSuccessStatusCode();
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>(Web, Token));
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string path) =>
        Assert.IsType<T>(await client.GetFromJsonAsync<T>(path, Web, Token));

    private static async Task StatusAsync(HttpClient client, string path, object request, HttpStatusCode status)
    {
        using var response = await client.PostAsJsonAsync(path, request, Web, Token);
        Assert.Equal(status, response.StatusCode);
    }

    private sealed record PlacementProbe(string Placement, Guid Item, bool Active);
}
