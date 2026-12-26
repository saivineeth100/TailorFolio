using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Profiles;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Drafts;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class Drafts(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter<RecordKind>(), new JsonStringEnumConverter<Visibility>(),
            new JsonStringEnumConverter<Priority>(), new JsonStringEnumConverter<RequirementSetting>(),
            new JsonStringEnumConverter<EvidenceStatus>() }
    };
    private readonly Operations accounts = new(host);

    [Fact]
    public async Task ForkKeepsAcceptedSourcesAndOriginalTextAcrossMasterCorrections()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}/resumes";
        var project = Guid.NewGuid();
        var job = new Job(Guid.NewGuid(), "Platform", "Engineer", new(2026, 12, 19), null, null, []);
        using var application = await client.PostAsJsonAsync($"/v1/workspaces/{owner.Workspace}/context/jobs",
            new Edit<Job>(Guid.NewGuid(), 0, job), Token);
        application.EnsureSuccessStatusCode();

        ProfileEdit Project(int expected, string overview) => new(Guid.NewGuid(), project, expected, RecordKind.Project,
            [new("name", "Dashboard", Visibility.Eligible), new("overview", overview, Visibility.Eligible),
             new("notes", "Synthetic private note")]);
        var profile = $"/v1/workspaces/{owner.Workspace}/profile";
        await PostAsync<SavedProfile>(client, profile, Project(0, "Built version one"));
        var request = new CreateDraft(Guid.NewGuid(), "Platform draft", job.Id, [new(project, 1, ["overview", "name"])], ["Original opening"]);
        await StatusAsync(client, path, request with { ExpectedApplicationVersion = 2 }, HttpStatusCode.PreconditionFailed);
        var first = await PostAsync<DraftReference>(client, path, request);

        await PostAsync<SavedProfile>(client, profile, Project(1, "Built version two"));
        var retry = await PostAsync<DraftReference>(client, path, request);
        Assert.Equal(first, retry);

        var fork = await PostAsync<DraftReference>(client, $"{path}/{first.Id}/fork",
            new ForkDraft(Guid.NewGuid(), "Leadership draft", first.Version));
        var original = await GetAsync<DraftSnapshot>(client, $"{path}/{first.Id}");
        var copy = await GetAsync<DraftSnapshot>(client, $"{path}/{fork.Id}");
        Assert.Equal(first.Id, copy.Draft.Parent);
        Assert.Equal(first.Version, copy.Draft.ParentVersion);
        Assert.Equal(job.Id, copy.Draft.Application);
        Assert.Equal(1, copy.Draft.ApplicationVersion);
        Assert.Equal(new[] { "Built version one", "Dashboard", "Original opening" }, copy.Fields.Select(f => f.Text));
        Assert.Equal(original.Fields.Select(f => f.Source), copy.Fields.Select(f => f.Source));
        Assert.Equal(project.ToString(), copy.Fields[0].Source?.Field.Record.Value);
        Assert.Equal("overview", copy.Fields[0].Source?.Field.Key.Value);
        Assert.Equal(1, copy.Fields[0].Source?.Version);
        Assert.Null(copy.Fields[2].Source);
        Assert.Equal(copy.Fields[0].Target.Item, copy.Fields[1].Target.Item);
        Assert.NotEqual(original.Fields[0].Target.Item.Value, copy.Fields[0].Target.Item.Value);
        Assert.Empty((await GetAsync<DraftComparison>(client, $"{path}/{first.Id}/compare/{fork.Id}")).Differences);

        var newer = await PostAsync<DraftReference>(client, path, request with
        {
            RequestId = Guid.NewGuid(),
            Selections = [new(project, 2, ["overview"])],
            OriginalText = []
        });
        var comparison = await GetAsync<DraftComparison>(client, $"{path}/{fork.Id}/compare/{newer.Id}");
        var changed = Assert.Single(comparison.Differences, difference => difference.Right != null);
        Assert.Equal("Built version one", changed.Left?.Text);
        Assert.Equal("Built version two", changed.Right?.Text);
        Assert.Equal(2, comparison.Differences.Count(difference => difference.Right is null));
        var page = await GetAsync<Api.Controllers.DraftsController.Page>(client, path);
        Assert.Equal(3, page.Drafts.Count);
        Assert.Null(page.Next);
    }

    [Fact]
    public async Task DraftsRejectForeignPrivateAndStaleSourcesAndKeepRetriesAtomic()
    {
        using var client = Accounts.Client(host);
        using var stranger = Accounts.Client(host);
        using var anonymous = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var other = await accounts.Register(stranger);
        var path = $"/v1/workspaces/{owner.Workspace}/resumes";
        var otherPath = $"/v1/workspaces/{other.Workspace}/resumes";
        var project = Guid.NewGuid();
        await PostAsync<SavedProfile>(client, $"/v1/workspaces/{owner.Workspace}/profile",
            new ProfileEdit(Guid.NewGuid(), project, 0, RecordKind.Project,
                [new("overview", "Owner project", Visibility.Eligible), new("notes", "Private")]));
        var request = new CreateDraft(Guid.NewGuid(), "Draft", null, [new(project, 1, ["overview"])], []);
        await StatusAsync(client, path, request with { Selections = [new(project, 1, ["overview", "notes"])] }, HttpStatusCode.NotFound);
        await StatusAsync(stranger, otherPath, request, HttpStatusCode.NotFound);
        await StatusAsync(client, path, request with { Selections = [new(project, 2, ["overview"])] }, HttpStatusCode.PreconditionFailed);
        Assert.Empty((await GetAsync<Api.Controllers.DraftsController.Page>(client, path)).Drafts);

        await using var firstDb = accounts.Independent();
        await using var secondDb = accounts.Independent();
        var firstStore = new DraftStore(firstDb, TimeProvider.System);
        var secondStore = new DraftStore(secondDb, TimeProvider.System);
        var results = await Task.WhenAll(firstStore.CreateAsync(owner, request, Token), secondStore.CreateAsync(owner, request, Token));
        var saved = Assert.IsType<DraftReference>(results[0].Saved);
        Assert.Equal(saved, results[1].Saved);
        Assert.Single((await GetAsync<Api.Controllers.DraftsController.Page>(client, path)).Drafts);
        await StatusAsync(client, path, request with { Title = "Changed" }, HttpStatusCode.Conflict);
        await StatusAsync(client, $"{path}/{saved.Id}/fork", new ForkDraft(Guid.NewGuid(), "Fork", 2), HttpStatusCode.PreconditionFailed);
        await StatusAsync(stranger, $"{otherPath}/{saved.Id}/fork", new ForkDraft(Guid.NewGuid(), "Fork", 1), HttpStatusCode.NotFound);

        using var denied = await stranger.GetAsync($"{path}/{saved.Id}", Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var missing = await stranger.GetAsync($"{otherPath}/{saved.Id}/compare/{saved.Id}", Token);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var unauthenticated = await anonymous.GetAsync($"{path}/{saved.Id}", Token);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

        // Query the database as the API role without a workspace predicate or owner setting.
        Assert.Equal(0, await secondDb.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM "DraftFields" WHERE "DraftId" = {saved.Id}
            """).SingleAsync(Token));
    }

    [Fact]
    public async Task CommandsPreserveSiblingWordingAndRequireReviewOfCorrectedSources()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}/resumes";
        var profile = $"/v1/workspaces/{owner.Workspace}/profile";
        var project = Guid.NewGuid();
        ProfileEdit Project(int expected, string overview, string title) => new(Guid.NewGuid(), project, expected, RecordKind.Project,
            [new("overview", overview, Visibility.Eligible), new("name", title, Visibility.Eligible)]);
        await PostAsync<SavedProfile>(client, profile, Project(0, "Built dashboard", "Dashboards"));
        var request = new CreateDraft(Guid.NewGuid(), "Draft", null, [new(project, 1, ["overview", "name"])], ["Opening"]);
        var first = await PostAsync<DraftReference>(client, path, request);
        var other = await PostAsync<DraftReference>(client, $"{path}/{first.Id}/fork", new ForkDraft(Guid.NewGuid(), "Sibling", 1));
        var firstPath = $"{path}/{first.Id}";
        var otherPath = $"{path}/{other.Id}";
        var original = await GetAsync<DraftSnapshot>(client, firstPath);
        var item = Guid.Parse(original.Fields[0].Target.Item.Value);
        var option = Guid.NewGuid();
        var edit = new EditDraft(Guid.NewGuid(), 1,
            [new("replace", item, "overview", "Built an internal dashboard"), new("lock", item, "overview"),
             new("hide", item, "overview"), new("save-option", item, "overview", "Short version", option)]);
        Assert.Equal(2, (await PostAsync<DraftReference>(client, firstPath + "/commands", edit)).Version);
        var hidden = (await GetAsync<DraftSnapshot>(client, firstPath)).Fields[0];
        Assert.True(hidden.Hidden);
        Assert.True(hidden.Locked);
        Assert.Equal("Built an internal dashboard", hidden.Replacement);
        var copy = await PostAsync<DraftReference>(client, firstPath + "/fork", new ForkDraft(Guid.NewGuid(), "Copy", 2));
        var copied = (await GetAsync<DraftSnapshot>(client, $"{path}/{copy.Id}")).Fields[0];
        Assert.True(copied.Hidden);
        Assert.True(copied.Locked);
        Assert.Equal(hidden.Text, copied.Text);

        var otherItem = Guid.Parse((await GetAsync<DraftSnapshot>(client, otherPath)).Fields[0].Target.Item.Value);
        var optionsPath = $"{otherPath}/items/{otherItem}/options?key=overview";
        var choices = await GetAsync<Api.Controllers.DraftsController.OptionPage>(client, optionsPath);
        Assert.False(Assert.Single(choices.Options).Stale);
        await PostAsync<DraftReference>(client, otherPath + "/commands",
            new EditDraft(Guid.NewGuid(), 1, [new("apply-option", otherItem, "overview", Option: option)]));

        var rejected = new EditDraft(Guid.NewGuid(), 2, [new("show", item, "overview"), new("replace", item, "name", "Other")]);
        await StatusAsync(client, firstPath + "/commands", rejected, HttpStatusCode.UnprocessableEntity);
        Assert.True((await GetAsync<DraftSnapshot>(client, firstPath)).Fields[0].Hidden);
        Assert.Equal(3, (await PostAsync<DraftReference>(client, firstPath + "/commands", rejected with
        {
            Commands = [new("show", item, "overview")]
        })).Version);
        Assert.Equal(2, (await PostAsync<DraftReference>(client, firstPath + "/commands", edit)).Version);
        Assert.Equal(1, (await PostAsync<DraftReference>(client, path, request)).Version);
        Assert.Equal(hidden.Text, (await GetAsync<DraftSnapshot>(client, firstPath)).Fields[0].Text);

        await PostAsync<SavedProfile>(client, profile, Project(1, "Built dashboard", "Deployment"));
        Assert.Null((await GetAsync<DraftSnapshot>(client, firstPath)).Fields[0].Review);
        await PostAsync<SavedProfile>(client, profile, Project(2, "Maintained dashboard", "Deployment"));
        var changed = (await GetAsync<DraftSnapshot>(client, firstPath)).Fields[0];
        Assert.Equal(new SourceReview(3, "Maintained dashboard"), changed.Review);
        Assert.Equal(hidden.Text, changed.Text);
        Assert.Equal("Built dashboard", changed.BaseText);
        Assert.True(Assert.Single((await GetAsync<Api.Controllers.DraftsController.OptionPage>(client, optionsPath)).Options).Stale);
        await StatusAsync(client, otherPath + "/commands",
            new EditDraft(Guid.NewGuid(), 2, [new("apply-option", otherItem, "overview", Option: option)]), HttpStatusCode.Conflict);

        await PostAsync<DraftReference>(client, firstPath + "/commands",
            new EditDraft(Guid.NewGuid(), 3, [new("adopt-source", item, "overview", SourceVersion: 3)]));
        var adopted = (await GetAsync<DraftSnapshot>(client, firstPath)).Fields[0];
        Assert.Equal(3, adopted.Source?.Version);
        Assert.Equal("Maintained dashboard", adopted.Text);
        Assert.True(adopted.Locked);
        Assert.Null(adopted.Replacement);
        Assert.Equal(hidden.Text, (await GetAsync<DraftSnapshot>(client, otherPath)).Fields[0].Text);
        Assert.Equal("Opening", (await GetAsync<DraftSnapshot>(client, firstPath)).Fields[2].Text);

        await using var firstDb = accounts.Independent();
        await using var secondDb = accounts.Independent();
        var firstEditor = new DraftStore(firstDb, TimeProvider.System);
        var secondEditor = new DraftStore(secondDb, TimeProvider.System);
        var concurrent = await Task.WhenAll(
            firstEditor.EditAsync(owner, first.Id, new(Guid.NewGuid(), 4, [new("hide", item, "overview")]), Token),
            secondEditor.EditAsync(owner, first.Id, new(Guid.NewGuid(), 4, [new("unlock", item, "overview")]), Token));
        Assert.Equal(5, Assert.Single(concurrent, result => result.Saved != null).Saved?.Version);
        Assert.Equal("VERSION_MISMATCH", Assert.Single(concurrent, result => result.Error != null).Error);
    }

    [Fact]
    public async Task ReorderAndSourceReviewCommitAtomicallyAndForkIndependently()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}/resumes";
        var profile = $"/v1/workspaces/{owner.Workspace}/profile";
        var project = Guid.NewGuid();
        ProfileEdit Project(int expected, string overview) => new(Guid.NewGuid(), project, expected, RecordKind.Project,
            [new("overview", overview, Visibility.Eligible), new("name", "Project", Visibility.Eligible)]);
        await PostAsync<SavedProfile>(client, profile, Project(0, "First description"));
        var first = await PostAsync<DraftReference>(client, path,
            new CreateDraft(Guid.NewGuid(), "Draft", null, [new(project, 1, ["overview", "name"])], ["Opening", "Closing"]));
        var resume = $"{path}/{first.Id}";
        var sibling = await PostAsync<DraftReference>(client, resume + "/fork", new ForkDraft(Guid.NewGuid(), "Sibling", 1));
        var original = await GetAsync<DraftSnapshot>(client, resume);
        var order = original.Fields.Select(field => Guid.Parse(field.Target.Item.Value)).Distinct().ToArray();
        Assert.True(original.Fields[0].AllowsWording);
        Assert.False(original.Fields[1].AllowsWording);
        await PostAsync<SavedProfile>(client, profile, Project(1, "Corrected description"));
        var request = new EditDraft(Guid.NewGuid(), 1,
            [new("keep-local", order[0], "overview", "Reviewed wording", SourceVersion: 2), new("lock", order[0], "overview")],
            new([project], [], []))
        { ItemOrder = [order[2], order[0], order[1]] };
        await StatusAsync(client, resume + "/commands", request with { ItemOrder = [order[2], order[0], order[0]] },
            HttpStatusCode.UnprocessableEntity);
        await StatusAsync(client, resume + "/commands", request with
        {
            Commands = [new("keep-local", order[0], "overview", "Unreviewed wording", SourceVersion: 1)]
        }, HttpStatusCode.PreconditionFailed);
        var unchanged = await GetAsync<DraftSnapshot>(client, resume);
        Assert.Equal(1, unchanged.Draft.Version);
        Assert.Empty(unchanged.Preferences!.Pinned);
        Assert.Equal(original.Fields.Select(field => field.Target), unchanged.Fields.Select(field => field.Target));

        var saved = await PostAsync<DraftReference>(client, resume + "/commands", request);
        Assert.Equal(2, saved.Version);
        Assert.Equal(saved, await PostAsync<DraftReference>(client, resume + "/commands", request));
        var reopened = await GetAsync<DraftSnapshot>(client, resume);
        Assert.Equal(new[] { "Closing", "Reviewed wording", "Project", "Opening" }, reopened.Fields.Select(field => field.Text));
        var wording = reopened.Fields[1];
        Assert.Equal(2, wording.Source?.Version);
        Assert.Equal("Corrected description", wording.BaseText);
        Assert.True(wording.Locked);
        Assert.Null(wording.Review);
        Assert.Equal(project, Assert.Single(reopened.Preferences!.Pinned));

        var independent = await GetAsync<DraftSnapshot>(client, $"{path}/{sibling.Id}");
        Assert.Equal(original.Fields.Select(field => field.Text), independent.Fields.Select(field => field.Text));
        Assert.Empty(independent.Preferences!.Pinned);
        Assert.NotNull(independent.Fields[0].Review);
        var copy = await PostAsync<DraftReference>(client, resume + "/fork", new ForkDraft(Guid.NewGuid(), "Copy", 2));
        var copied = await GetAsync<DraftSnapshot>(client, $"{path}/{copy.Id}");
        Assert.Equal(reopened.Fields.Select(field => field.Text), copied.Fields.Select(field => field.Text));
        Assert.NotEqual(reopened.Fields[1].Target.Item, copied.Fields[1].Target.Item);
        Assert.Equal(project, Assert.Single(copied.Preferences!.Pinned));
    }

    [Fact]
    public async Task ReusedStoreChecksTheLatestVersionAndEditsTheLatestFieldState()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}/resumes";
        var draft = await PostAsync<DraftReference>(client, path, new CreateDraft(Guid.NewGuid(), "Draft", null, [], ["Opening"]));
        var initial = await GetAsync<DraftSnapshot>(client, $"{path}/{draft.Id}");
        var item = Guid.Parse(Assert.Single(initial.Fields).Target.Item.Value);
        await using var db = accounts.Independent();
        var store = new DraftStore(db, TimeProvider.System);
        var first = new EditDraft(Guid.NewGuid(), 1, [new("lock", item, "text")]);
        Assert.Equal(2, (await store.EditAsync(owner, draft.Id, first, Token)).Saved?.Version);

        var independent = new EditDraft(Guid.NewGuid(), 2,
            [new("replace", item, "text", "Second wording"), new("hide", item, "text")]);
        Assert.Equal(3, (await PostAsync<DraftReference>(client, $"{path}/{draft.Id}/commands", independent)).Version);

        var show = new EditDraft(Guid.NewGuid(), 2, [new("show", item, "text")]);
        Assert.Equal("VERSION_MISMATCH", (await store.EditAsync(owner, draft.Id, show, Token)).Error);
        var current = show with { ExpectedVersion = 3 };
        Assert.Equal(4, (await store.EditAsync(owner, draft.Id, current, Token)).Saved?.Version);
        var saved = await GetAsync<DraftSnapshot>(client, $"{path}/{draft.Id}");
        var field = Assert.Single(saved.Fields);
        Assert.Equal(4, saved.Draft.Version);
        Assert.False(field.Hidden);
        Assert.True(field.Locked);
        Assert.Equal("Second wording", field.Text);
    }

    [Fact]
    public async Task AwardingBodyIsProtectedEvenInABatchWithEditableSignificance()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}";
        var award = Guid.NewGuid();
        await PostAsync<SavedProfile>(client, path + "/profile", new ProfileEdit(Guid.NewGuid(), award, 0, RecordKind.Award,
            [new("body", "Academy", Visibility.Eligible), new("significance", "Annual award", Visibility.Eligible)]));
        var draft = await PostAsync<DraftReference>(client, path + "/resumes",
            new CreateDraft(Guid.NewGuid(), "Draft", null, [new(award, 1, ["body", "significance"])], []));
        var url = $"{path}/resumes/{draft.Id}";
        var item = Guid.Parse((await GetAsync<DraftSnapshot>(client, url)).Fields[0].Target.Item.Value);
        var wording = new DraftCommand("replace", item, "significance", "Recognized annually");
        var attempt = new EditDraft(Guid.NewGuid(), 1, [wording, new("replace", item, "body", "Other")]);
        await StatusAsync(client, url + "/commands", attempt, HttpStatusCode.UnprocessableEntity);
        var original = await GetAsync<DraftSnapshot>(client, url);
        Assert.Equal(1, original.Draft.Version);
        Assert.All(original.Fields, field => Assert.Null(field.Replacement));
        await PostAsync<DraftReference>(client, url + "/commands", attempt with { Commands = [wording] });
        var edited = await GetAsync<DraftSnapshot>(client, url);
        Assert.Equal("Academy", edited.Fields[0].Text);
        Assert.Equal(wording.Text, edited.Fields[1].Text);
    }

    [Fact]
    public async Task CurrentPolicyProtectsAcceptedFactsAndPreventsFallbackToOlderEligibleFields()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}";
        var project = Guid.NewGuid();
        const string key = "custom.scope";
        ProfileEdit Revision(int version, Visibility visibility, bool descriptive) =>
            new(Guid.NewGuid(), project, version, RecordKind.Project,
                [new(key, "Original scope", visibility, Label: "Scope", Descriptive: descriptive)]);

        await PostAsync<SavedProfile>(client, path + "/profile", Revision(0, Visibility.Eligible, true));
        var create = new CreateDraft(Guid.NewGuid(), "Draft", null, [new(project, 1, [key])], []);
        var draft = await PostAsync<DraftReference>(client, path + "/resumes", create);
        var url = $"{path}/resumes/{draft.Id}";
        async Task<DraftField> ReadField() => Assert.Single((await GetAsync<DraftSnapshot>(client, url)).Fields);
        var item = Guid.Parse((await ReadField()).Target.Item.Value);
        var edit = new EditDraft(Guid.NewGuid(), 1, [new("replace", item, key, "Local wording")]);
        await PostAsync<DraftReference>(client, url + "/commands", edit);
        Assert.Equal("Local wording", (await ReadField()).Text);

        await PostAsync<SavedProfile>(client, path + "/profile", Revision(1, Visibility.Eligible, false));
        var fact = await ReadField();
        Assert.Equal("Original scope", fact.Text);
        Assert.Equal("Local wording", fact.Replacement);
        var retry = edit with { RequestId = Guid.NewGuid(), ExpectedVersion = 2 };
        await StatusAsync(client, url + "/commands", retry, HttpStatusCode.UnprocessableEntity);

        await PostAsync<SavedProfile>(client, path + "/profile", Revision(2, Visibility.Hidden, false));
        var unavailable = await ReadField();
        Assert.True(unavailable.SourceUnavailable);
        Assert.Equal(fact.Text, unavailable.Text);
        Assert.Equal(fact.Replacement, unavailable.Replacement);
        await StatusAsync(client, url + "/commands", retry, HttpStatusCode.NotFound);
        var hidden = create with { RequestId = Guid.NewGuid(), Selections = [new(project, 3, [key])] };
        await StatusAsync(client, path + "/resumes", hidden, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SearchUsesPreferencesFromOnlyTheRequestedForkAfterEligibility()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}";
        var job = new Job(Guid.NewGuid(), "Platform", "Engineer", new(2026, 12, 19), null, null, []);
        await PostAsync<WriteResult>(client, path + "/context/jobs", new Edit<Job>(Guid.NewGuid(), 0, job));
        var pinned = Guid.NewGuid();
        var preferred = Guid.NewGuid();
        var manual = Guid.NewGuid();
        foreach (var id in new[] { pinned, preferred, manual })
            await PostAsync<SavedProfile>(client, path + "/profile", new ProfileEdit(Guid.NewGuid(), id, 0, RecordKind.Project,
                [new("overview", "Built dashboard", Visibility.Eligible)], ManualOnly: id == manual));

        var parent = await PostAsync<DraftReference>(client, path + "/resumes",
            new CreateDraft(Guid.NewGuid(), "Draft", job.Id, [new(pinned, 1, ["overview"])], []));
        var sibling = await PostAsync<DraftReference>(client, $"{path}/resumes/{parent.Id}/fork",
            new ForkDraft(Guid.NewGuid(), "Sibling", 1));
        string Draft(DraftReference reference) => $"{path}/resumes/{reference.Id}";
        await PostAsync<DraftReference>(client, Draft(parent) + "/commands",
            new EditDraft(Guid.NewGuid(), 1, [], new([pinned, manual], [], [])));
        await PostAsync<DraftReference>(client, Draft(sibling) + "/commands",
            new EditDraft(Guid.NewGuid(), 1, [], new([], [preferred], [pinned])));
        var query = new SearchRequest(1, [new("dashboard", Priority.Required, RequirementSetting.HandsOn)]);
        var first = await PostAsync<SearchResult>(client, Draft(parent) + "/evidence/search", query);
        Assert.Equal(new[] { pinned, preferred }, first.Assessments[0].Matches.Select(m => m.Record));
        var second = await PostAsync<SearchResult>(client, Draft(sibling) + "/evidence/search", query);
        Assert.Equal(preferred, Assert.Single(second.Assessments[0].Matches).Record);
        Assert.Single((await GetAsync<DraftSnapshot>(client, Draft(sibling))).Fields);

        await PostAsync<WriteResult>(client, path + "/context/jobs",
            new Edit<Job>(Guid.NewGuid(), 1, job with { ExcludedRecords = [pinned] }));
        var changed = await PostAsync<SearchResult>(client, Draft(parent) + "/evidence/search", query with { DescriptionVersion = 2 });
        Assert.Equal(preferred, Assert.Single(changed.Assessments[0].Matches).Record);
    }

    private static async Task<T> PostAsync<T>(HttpClient client, string path, object request)
    {
        using var response = await client.PostAsJsonAsync(path, request, Web, Token);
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
}
