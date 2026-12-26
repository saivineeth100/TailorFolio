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
using ResolvedPreview = TailorFolio.ResumeEngine.Documents.DocumentPreview;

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
    public async Task ManualIsolationKeepsForksBoundToTheirAcceptedSourcesThroughCorrectionAndRetry()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var workspace = $"/v1/workspaces/{owner.Workspace}";
        var profile = workspace + "/profile";
        var resumes = workspace + "/resumes";
        var about = Guid.NewGuid();
        var project = Guid.NewGuid();
        var credential = Guid.NewGuid();
        var achievement = Guid.NewGuid();

        Task<SavedProfile> Save(Guid record, int expected, RecordKind kind, params ProfileField[] fields) =>
            PostAsync<SavedProfile>(client, profile, new ProfileEdit(Guid.NewGuid(), record, expected, kind, fields));
        Task<SavedProfile> Summary(int expected, string value) => Save(about, expected, RecordKind.About,
            new("displayName", "Mira Rao", Visibility.Eligible), new("summary", value, Visibility.Eligible));
        Task<SavedProfile> Achievement(int expected, string result) => Save(achievement, expected, RecordKind.Achievement,
            new("text", $"Reduced review time by {result} percent", Visibility.Eligible),
            new("result", result, Visibility.Eligible), new("unit", "%", Visibility.Eligible));

        for (var version = 1; version <= 4; version++)
            Assert.Equal(version, (await Summary(version - 1, $"Accepted summary v{version}")).Version);
        await Save(project, 0, RecordKind.Project, new("name", "Deployment status", Visibility.Eligible),
            new("overview", "Published deployment status", Visibility.Eligible, ManualOnly: true));
        await Save(credential, 0, RecordKind.Certification, new("credential", "Monitoring certificate", Visibility.Eligible),
            new("description", "Covered access management", Visibility.Eligible));
        await Achievement(0, "28");

        var create = new CreateDraft(Guid.NewGuid(), "F1", null,
            [new(about, 4, ["displayName", "summary"]), new(project, 1, ["name", "overview"]),
                new(credential, 1, ["credential", "description"]), new(achievement, 1, ["text", "result", "unit"])], []);
        var first = await PostAsync<DraftReference>(client, resumes, create);
        var second = await PostAsync<DraftReference>(client, $"{resumes}/{first.Id}/fork", new ForkDraft(Guid.NewGuid(), "F2", 1));
        var firstPath = $"{resumes}/{first.Id}";
        var secondPath = $"{resumes}/{second.Id}";
        Task<DraftSnapshot> Read(string path) => GetAsync<DraftSnapshot>(client, path);
        static DraftField Field(DraftSnapshot draft, string key) => Assert.Single(draft.Fields, f => f.Target.Key.Value == key);
        static Guid Item(DraftSnapshot draft, string key) => Guid.Parse(Field(draft, key).Target.Item.Value);
        async Task<ResolvedPreview> Preview(Guid draft)
        {
            var path = $"{workspace}/design-studio/drafts/{draft}";
            var design = await GetAsync<StudioDraft>(client, path);
            return await PostAsync<ResolvedPreview>(client, path + "/preview", new StudioCandidate(design.Reference.DraftVersion, design.Design));
        }

        var initialFirst = await Read(firstPath);
        var initialSecond = await Read(secondPath);
        var summary = Item(initialFirst, "summary");
        var description = Item(initialFirst, "description");
        var achievementItem = Item(initialFirst, "text");
        var summaryOption = Guid.NewGuid();
        var achievementOption = Guid.NewGuid();
        var edit = new EditDraft(Guid.NewGuid(), 1,
            [new("replace", summary, "summary", "Builds tools"), new("lock", summary, "summary"),
                new("save-option", summary, "summary", "Technical summary", summaryOption),
                new("replace", description, "description", "Studied access management"), new("hide", description, "description"),
                new("replace", achievementItem, "text", "Cut review time by 28 percent"),
                new("save-option", achievementItem, "text", "Review time", achievementOption)]);
        var firstEdited = await PostAsync<DraftReference>(client, firstPath + "/commands", edit);
        Assert.Equal(firstEdited, await PostAsync<DraftReference>(client, firstPath + "/commands", edit));
        Assert.Equal(first, await PostAsync<DraftReference>(client, resumes, create));
        var secondSummary = Item(initialSecond, "summary");
        await PostAsync<DraftReference>(client, secondPath + "/commands",
            new EditDraft(Guid.NewGuid(), 1, [new("replace", secondSummary, "summary", "Designs dashboards")]));

        var hidden = await Read(firstPath);
        Assert.Equal(firstEdited.Version, hidden.Draft.Version);
        Assert.True(Field(hidden, "description").Hidden);
        Assert.Equal("Studied access management", Field(hidden, "description").Replacement);
        var hiddenPreview = await Preview(first.Id);
        Assert.DoesNotContain("Studied access management", JsonSerializer.Serialize(hiddenPreview.Owner), StringComparison.Ordinal);
        Assert.Contains("Builds tools", JsonSerializer.Serialize(hiddenPreview.Owner), StringComparison.Ordinal);
        Assert.Contains(hiddenPreview.OwnerReferences, reference => reference.Source == Field(hidden, "summary").Source &&
            reference.Field == Field(hidden, "summary").Target && reference.Locked);
        Assert.Contains("Published deployment status", JsonSerializer.Serialize(hiddenPreview.Owner), StringComparison.Ordinal);
        Assert.DoesNotContain("Published deployment status", JsonSerializer.Serialize(hiddenPreview.Recipient), StringComparison.Ordinal);

        var shown = await PostAsync<DraftReference>(client, firstPath + "/commands",
            new EditDraft(Guid.NewGuid(), firstEdited.Version, [new("show", description, "description")]));
        Assert.Contains("Studied access management", JsonSerializer.Serialize((await Preview(first.Id)).Owner), StringComparison.Ordinal);
        Assert.Equal("Covered access management", Field(await Read(secondPath), "description").Text);
        var copy = await PostAsync<DraftReference>(client, firstPath + "/fork", new ForkDraft(Guid.NewGuid(), "F1 copy", shown.Version));
        var copied = Field(await Read($"{resumes}/{copy.Id}"), "summary");
        Assert.NotEqual(summary, Guid.Parse(copied.Target.Item.Value));
        Assert.Equal(Field(initialFirst, "summary").Source, copied.Source);
        Assert.Equal(Field(initialSecond, "summary").Source, copied.Source);
        Assert.Equal(about.ToString(), copied.Source?.Field.Record.Value);
        Assert.Equal("summary", copied.Source?.Field.Key.Value);
        Assert.Equal(4, copied.Source?.Version);
        Assert.Equal("Builds tools", copied.Text);
        Assert.True(copied.Locked);

        await Achievement(1, "26");
        var corrected = await Read(firstPath);
        Assert.Equal(new SourceReview(2, "26"), Field(corrected, "result").Review);
        Assert.Equal("28", Field(corrected, "result").Text);
        Assert.Equal("Cut review time by 28 percent", Field(corrected, "text").Text);
        foreach (var key in new[] { "summary", "overview", "description" })
            Assert.Null(Field(corrected, key).Review);
        await StatusAsync(client, firstPath + "/commands",
            new EditDraft(Guid.NewGuid(), shown.Version, [new("apply-option", achievementItem, "text", Option: achievementOption)]),
            HttpStatusCode.Conflict);

        Assert.Equal(5, (await Summary(4, "Corrected summary v5")).Version);
        var beforeAdoption = await Read(firstPath);
        var sibling = await Read(secondPath);
        Assert.Equal(shown.Version, beforeAdoption.Draft.Version);
        Assert.Equal("Builds tools", Field(beforeAdoption, "summary").Text);
        Assert.Equal("Designs dashboards", Field(sibling, "summary").Text);
        Assert.Equal(new SourceReview(5, "Corrected summary v5"), Field(beforeAdoption, "summary").Review);
        Assert.Equal(Field(beforeAdoption, "summary").Review, Field(sibling, "summary").Review);
        Assert.Equal(4, Field(sibling, "summary").Source?.Version);
        Assert.Contains((await Preview(first.Id)).Diagnostics,
            diagnostic => diagnostic.Code == "SOURCE_CHANGED" && diagnostic.Field?.Key.Value == "summary");
        var options = await GetAsync<Api.Controllers.DraftsController.OptionPage>(client, $"{firstPath}/items/{summary}/options?key=summary");
        Assert.True(Assert.Single(options.Options).Stale);
        await StatusAsync(client, firstPath + "/commands",
            new EditDraft(Guid.NewGuid(), shown.Version, [new("apply-option", summary, "summary", Option: summaryOption)]), HttpStatusCode.Conflict);

        var kept = await PostAsync<DraftReference>(client, firstPath + "/commands",
            new EditDraft(Guid.NewGuid(), shown.Version, [new("keep-local", summary, "summary", "Builds tools", SourceVersion: 5)]));
        var master = await client.GetStringAsync(profile, Token);
        var reset = new EditDraft(Guid.NewGuid(), kept.Version, [new("reset", summary, "summary")]);
        var saved = await PostAsync<DraftReference>(client, firstPath + "/commands", reset);
        Assert.Equal(saved, await PostAsync<DraftReference>(client, firstPath + "/commands", reset));
        var adopted = await Read(firstPath);
        Assert.Equal(5, Field(adopted, "summary").Source?.Version);
        Assert.Null(Field(adopted, "summary").Replacement);
        Assert.Null(Field(adopted, "summary").Review);
        Assert.True(Field(adopted, "summary").Locked);
        Assert.Equal("Corrected summary v5", Field(adopted, "summary").Text);
        Assert.Equal(Field(beforeAdoption, "description"), Field(adopted, "description"));
        Assert.Equal(Field(beforeAdoption, "text"), Field(adopted, "text"));
        Assert.Equal(sibling.Fields, (await Read(secondPath)).Fields);
        Assert.Equal(master, await client.GetStringAsync(profile, Token));
        Assert.Equal(3, (await GetAsync<Api.Controllers.DraftsController.Page>(client, resumes)).Drafts.Count);
    }

    [Theory]
    [InlineData(RecordKind.About, "headline", "displayName")]
    [InlineData(RecordKind.Contact, "label", "email")]
    [InlineData(RecordKind.Employment, "overview", "employer")]
    [InlineData(RecordKind.Project, "overview", "name")]
    [InlineData(RecordKind.Certification, "description", "issuer")]
    [InlineData(RecordKind.License, "description", "credential")]
    [InlineData(RecordKind.Education, "coursework", "institution")]
    [InlineData(RecordKind.Course, "outcomes", "title")]
    [InlineData(RecordKind.Skill, "example", "proficiency")]
    [InlineData(RecordKind.Language, "example", "label")]
    [InlineData(RecordKind.Award, "significance", "body")]
    [InlineData(RecordKind.Publication, "abstract", "authors")]
    [InlineData(RecordKind.Volunteering, "impact", "organization")]
    [InlineData(RecordKind.Custom, "custom.description", "custom.fact")]
    public async Task ManualWordingIsIsolatedAndMixedFactChangesAreAtomic(RecordKind kind, string wordingKey, string factKey)
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var workspace = $"/v1/workspaces/{owner.Workspace}";
        var profile = workspace + "/profile";
        var resumes = workspace + "/resumes";
        var record = Guid.NewGuid();
        const string accepted = "Accepted wording";
        const string localFirst = "First resume wording";
        const string localSecond = "Second resume wording";
        var fact = kind == RecordKind.Contact ? "contact@example.invalid" : "Recorded fact";
        var custom = kind == RecordKind.Custom;
        await PostAsync<SavedProfile>(client, profile, new ProfileEdit(Guid.NewGuid(), record, 0, kind,
            [new(wordingKey, accepted, Visibility.Eligible, Label: custom ? "Description" : null, Descriptive: custom),
                new(factKey, fact, Visibility.Eligible, Label: custom ? "Fact" : null)]));
        var master = await client.GetStringAsync(profile, Token);
        var first = await PostAsync<DraftReference>(client, resumes,
            new CreateDraft(Guid.NewGuid(), "F1", null, [new(record, 1, [wordingKey, factKey])], []));
        var firstPath = $"{resumes}/{first.Id}";
        var second = await PostAsync<DraftReference>(client, firstPath + "/fork", new ForkDraft(Guid.NewGuid(), "F2", 1));
        var secondPath = $"{resumes}/{second.Id}";
        Task<DraftSnapshot> Read(string path) => GetAsync<DraftSnapshot>(client, path);
        DraftField Wording(DraftSnapshot snapshot) => Assert.Single(snapshot.Fields, f => f.Target.Key.Value == wordingKey);
        DraftField Fact(DraftSnapshot snapshot) => Assert.Single(snapshot.Fields, f => f.Target.Key.Value == factKey);
        var originalFirst = await Read(firstPath);
        var originalSecond = await Read(secondPath);
        Assert.True(Wording(originalFirst).AllowsWording);
        Assert.False(Fact(originalFirst).AllowsWording);
        var item = Guid.Parse(Wording(originalFirst).Target.Item.Value);
        var otherItem = Guid.Parse(Wording(originalSecond).Target.Item.Value);
        await StatusAsync(client, firstPath + "/commands", new EditDraft(Guid.NewGuid(), 1,
            [new("replace", item, wordingKey, localFirst), new("replace", item, factKey, "Invented fact")]),
            HttpStatusCode.UnprocessableEntity);
        var rejected = await Read(firstPath);
        Assert.Equal(1, rejected.Draft.Version);
        Assert.Equal(originalFirst.Fields, rejected.Fields);

        await PostAsync<DraftReference>(client, secondPath + "/commands",
            new EditDraft(Guid.NewGuid(), 1, [new("replace", otherItem, wordingKey, localSecond)]));
        var sibling = await Read(secondPath);
        Assert.Equal(localSecond, Wording(sibling).Text);

        async Task<DraftField> EditFirst(int version, params DraftCommand[] commands)
        {
            await PostAsync<DraftReference>(client, firstPath + "/commands", new EditDraft(Guid.NewGuid(), version, commands));
            var saved = await Read(firstPath);
            Assert.Equal(Fact(originalFirst), Fact(saved));
            Assert.Equal(sibling.Fields, (await Read(secondPath)).Fields);
            Assert.Equal(master, await client.GetStringAsync(profile, Token));
            var current = Wording(saved);
            Assert.Equal(Wording(originalFirst).Source, current.Source);
            return current;
        }

        Assert.Equal(localFirst, (await EditFirst(1, new DraftCommand("replace", item, wordingKey, localFirst))).Text);
        var hidden = await EditFirst(2, new DraftCommand("hide", item, wordingKey));
        Assert.True(hidden.Hidden);
        Assert.Equal(localFirst, hidden.Replacement);
        var restored = await EditFirst(3, new DraftCommand("show", item, wordingKey));
        Assert.False(restored.Hidden);
        Assert.Equal(localFirst, restored.Text);
        var reset = await EditFirst(4, new DraftCommand("reset", item, wordingKey));
        Assert.Equal(accepted, reset.Text);
        Assert.Null(reset.Replacement);
    }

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

        await PostAsync<WriteResult>(client, path + "/context/jobs", new Edit<Job>(Guid.NewGuid(), 2, job));
        await PostAsync<SavedProfile>(client, path + "/profile", new ProfileEdit(Guid.NewGuid(), pinned, 1, RecordKind.Project,
            [new("overview", "Built dashboard", Visibility.Eligible)], ManualOnly: true));
        var latest = query with { DescriptionVersion = 3 };
        foreach (var draft in new[] { parent, sibling })
        {
            var filtered = await PostAsync<SearchResult>(client, Draft(draft) + "/evidence/search", latest);
            Assert.Equal(preferred, Assert.Single(filtered.Assessments[0].Matches).Record);
            Assert.Equal("Built dashboard", Assert.Single((await GetAsync<DraftSnapshot>(client, Draft(draft))).Fields).Text);
        }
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
