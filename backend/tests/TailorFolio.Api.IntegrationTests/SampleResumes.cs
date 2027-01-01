using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using TailorFolio.Api.Controllers;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Profiles;
using TailorFolio.Domain.Profiles;
using ResolvedPreview = TailorFolio.ResumeEngine.Documents.DocumentPreview;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class SampleResumes(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter<RecordKind>(), new JsonStringEnumConverter<Visibility>(),
            new JsonStringEnumConverter<MeasurementSignals>(), new JsonStringEnumConverter<LinkDelivery>() }
    };

    [Fact]
    public async Task DraftOverridesReplaceEditApprovalAndSharingForOnlyOneResume()
    {
        using var owner = Accounts.Client(host);
        using var guest = Accounts.Client(host);
        var accounts = new Accounts(host);
        await accounts.Register(owner);
        var email = await accounts.Register(guest);
        var root = "/v1/workspaces/" + await Accounts.Read(owner, "/v1/workspaces/current", "id");
        (await owner.PostAsJsonAsync(root + "/members", new { email, role = "Editor" }, Token)).EnsureSuccessStatusCode();
        var samples = await PostAsync<DraftsController.Page>(owner, root + "/resumes/sample", new { });
        var draft = samples.Drafts[0];
        var path = $"{root}/resumes/{draft.Id}";
        var studio = await GetAsync<StudioDraft>(owner, $"{root}/design-studio/drafts/{draft.Id}");
        var save = new SaveDraftDesign(Guid.NewGuid(), draft.Version, studio.Design);
        var assignment = root + "/permissions/assignments";
        (await owner.PutAsJsonAsync(assignment, new { email, draft = draft.Id, role = "Reviewer" }, Token)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await guest.PostAsJsonAsync(path + "/design", save, Web, Token)).StatusCode);
        var sibling = samples.Drafts[1];
        var other = await GetAsync<StudioDraft>(guest, $"{root}/design-studio/drafts/{sibling.Id}");
        await PostAsync<DraftDesignVersion>(guest, $"{root}/resumes/{sibling.Id}/design",
            new SaveDraftDesign(Guid.NewGuid(), sibling.Version, other.Design));
        var design = await PostAsync<DraftDesignVersion>(owner, path + "/design", save);
        var review = await PostAsync<RevisionReview>(guest, path + "/revisions/review", new ReviewRevision());
        var freeze = new FreezeRevision(Guid.NewGuid(), design.DraftVersion, design.Version, Assert.IsType<string>(review.Approval));
        var revision = await PostAsync<RevisionSummary>(guest, path + "/revisions", freeze);
        var request = new CreateDistribution(Guid.NewGuid(), revision.Id, DateTimeOffset.UtcNow.AddDays(1));
        Assert.Equal(HttpStatusCode.NotFound, (await guest.PostAsJsonAsync(root + "/distributions", request, Web, Token)).StatusCode);
        (await owner.PutAsJsonAsync(assignment, new { email, draft = draft.Id, expectedRole = "Reviewer" }, Token)).EnsureSuccessStatusCode();
        await PostAsync<DistributionReference>(guest, root + "/distributions", request);
    }

    [Fact]
    public async Task StudioRolesSeparateEditingApprovalAndDelivery()
    {
        async Task<HttpClient> SignIn(string name)
        {
            var client = Accounts.Client(host);
            async Task Csrf()
            {
                client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
                client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await Accounts.Read(client, "/v1/auth/csrf", "token"));
            }
            await Csrf();
            var login = await client.PostAsJsonAsync("/v1/auth/login", new { email = name + "@example.test", password = "Demo@123456" }, Token);
            login.EnsureSuccessStatusCode();
            await Csrf();
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/v1/admin/users", Token)).StatusCode);
            return client;
        }
        using var admin = await SignIn("admin");
        using var editor = await SignIn("editor");
        using var reviewer = await SignIn("reviewer");
        using var viewer = await SignIn("viewer");
        var id = await Accounts.Read(admin, "/v1/workspaces/current", "id");
        var root = $"/v1/workspaces/{id}";
        foreach (var client in new[] { editor, reviewer, viewer })
            Assert.Equal(id, await Accounts.Read(client, "/v1/workspaces/current", "id"));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(root + "/members", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await editor.GetAsync(root + "/members", Token)).StatusCode);
        var samples = await PostAsync<DraftsController.Page>(editor, root + "/resumes/sample", new { });
        var draft = samples.Drafts[0];
        var path = $"{root}/resumes/{draft.Id}";
        var studio = await GetAsync<StudioDraft>(editor, $"{root}/design-studio/drafts/{draft.Id}");
        var save = new SaveDraftDesign(Guid.NewGuid(), draft.Version, studio.Design);
        Assert.Equal(HttpStatusCode.NotFound, (await reviewer.PostAsJsonAsync(path + "/design", save, Web, Token)).StatusCode);
        var design = await PostAsync<DraftDesignVersion>(editor, path + "/design", save);
        var review = await PostAsync<RevisionReview>(reviewer, path + "/revisions/review", new ReviewRevision());
        var freeze = new FreezeRevision(Guid.NewGuid(), design.DraftVersion, design.Version, Assert.IsType<string>(review.Approval))
        { Name = "First review" };
        foreach (var denied in new[] { editor, viewer })
            Assert.Equal(HttpStatusCode.NotFound, (await denied.PostAsJsonAsync(path + "/revisions", freeze, Web, Token)).StatusCode);
        var revision = await PostAsync<RevisionSummary>(reviewer, path + "/revisions", freeze);
        var library = await GetAsync<JsonElement[]>(viewer, root + "/library");
        Assert.Equal(revision.Id, Assert.Single(library).GetProperty("id").GetGuid());
        var request = new CreateDistribution(Guid.NewGuid(), revision.Id, DateTimeOffset.UtcNow.AddDays(1));
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.PostAsJsonAsync(root + "/distributions", request, Web, Token)).StatusCode);
        await PostAsync<DistributionReference>(editor, root + "/distributions", request);
        Assert.Equal(1, Assert.Single(await GetAsync<JsonElement[]>(admin, root + "/library?sharing=true")).GetProperty("activeLinks").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await reviewer.GetAsync(root + "/library?sharing=true", Token)).StatusCode);
    }

    [Fact]
    public async Task SamplesPersistThroughRetriesAndOpenInDesignStudio()
    {
        var accounts = new Operations(host);
        using var client = Accounts.Client(host);
        using var anonymous = Accounts.Client(host);
        using var stranger = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var other = await accounts.Register(stranger);
        var root = $"/v1/workspaces/{owner.Workspace}";
        var sample = root + "/resumes/sample";
        using var unauthenticated = await anonymous.PostAsJsonAsync(sample, new { }, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        using var crossOwner = await stranger.PostAsJsonAsync(sample, new { }, Token);
        Assert.Equal(HttpStatusCode.NotFound, crossOwner.StatusCode);

        var retries = await Task.WhenAll(PostAsync<DraftsController.Page>(client, sample, new { }),
            PostAsync<DraftsController.Page>(client, sample, new { }));
        var drafts = retries[0].Drafts;
        Assert.Equal(2, drafts.Count);
        Assert.Equal(drafts.Select(draft => draft.Id).Order(), retries[1].Drafts.Select(draft => draft.Id).Order());
        var saved = await GetAsync<DraftsController.Page>(client, root + "/resumes");
        Assert.Equal(drafts.Select(draft => draft.Id).Order(), saved.Drafts.Select(draft => draft.Id).Order());
        var profile = await GetAsync<ProfilesController.Page>(client, root + "/profile");
        var about = Assert.Single(profile.Entries, entry => entry.Kind == RecordKind.About);
        Assert.Contains(about.Fields, field => field is { Key: "displayName", Value: "Sai Vineeth Tallapudi" });
        Assert.DoesNotContain(profile.Entries.SelectMany(entry => entry.Fields), field => field.Key is "email" or "phone");
        var tally = Assert.Single(profile.Entries, entry => entry.Kind == RecordKind.Project &&
            entry.Fields.Any(field => field is { Key: "name", Value: "TallyConnector" }));
        Assert.Contains(profile.Entries, entry => entry.Kind == RecordKind.Achievement && entry.ParentId == tally.Id);
        Assert.Empty((await GetAsync<DraftsController.Page>(stranger, $"/v1/workspaces/{other.Workspace}/resumes")).Drafts);

        var summaries = new List<DraftField>();
        foreach (var sampleDraft in drafts)
        {
            var draft = await GetAsync<DraftSnapshot>(client, $"{root}/resumes/{sampleDraft.Id}");
            var summary = Assert.Single(draft.Fields, field => field.Target.Key.Value == "summary");
            Assert.Equal(about.Source(new("summary")), summary.Source);
            summaries.Add(summary);
            var studio = $"{root}/design-studio/drafts/{sampleDraft.Id}";
            var design = await GetAsync<StudioDraft>(client, studio);
            var preview = await PostAsync<ResolvedPreview>(client, studio + "/preview",
                new StudioCandidate(design.Reference.DraftVersion, design.Design));
            Assert.Contains(summary.Text, JsonSerializer.Serialize(preview.Owner), StringComparison.Ordinal);
            Assert.Contains("Sai Vineeth Tallapudi", JsonSerializer.Serialize(preview.Recipient), StringComparison.Ordinal);
            Assert.Contains(preview.Recipient.Destinations, destination =>
                destination.Destination == "https://github.com/Accounting-Companion/TallyConnector");
        }
        Assert.NotEqual(summaries[0].Text, summaries[1].Text);
        var path = $"{root}/resumes/{drafts[0].Id}";
        await PostAsync<DraftReference>(client, path + "/commands",
            new EditDraft(Guid.NewGuid(), drafts[0].Version,
                [new("replace", Guid.Parse(summaries[0].Target.Item.Value), "summary", "My sample edit")]));
        await PostAsync<DraftsController.Page>(client, sample, new { });
        var reopened = await GetAsync<DraftSnapshot>(client, path);
        Assert.Equal("My sample edit", Assert.Single(reopened.Fields, field => field.Target.Key.Value == "summary").Text);
    }

    [Fact]
    public async Task AnySampleCanReplaceTheHomepageOnlyThroughAnApprovedRevision()
    {
        using var client = Accounts.Client(host);
        using var visitor = Accounts.Client(host);
        var owner = await new Operations(host).Register(client);
        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(owner.Actor))!, "Admin")).Succeeded);
        var root = $"/v1/workspaces/{owner.Workspace}";
        var before = await Revisions.HomepageAsync(visitor);
        var samples = await PostAsync<DraftsController.Page>(client, root + "/resumes/sample", new { });
        Assert.Equal(2, samples.Drafts.Count);

        foreach (var draft in samples.Drafts)
        {
            var path = $"{root}/resumes/{draft.Id}";
            var studio = await GetAsync<StudioDraft>(client, $"{root}/design-studio/drafts/{draft.Id}");
            var design = await PostAsync<DraftDesignVersion>(client, path + "/design",
                new SaveDraftDesign(Guid.NewGuid(), draft.Version, studio.Design));
            var review = await PostAsync<RevisionReview>(client, path + "/revisions/review", new ReviewRevision());
            var revision = await PostAsync<RevisionSummary>(client, path + "/revisions",
                new FreezeRevision(Guid.NewGuid(), design.DraftVersion, design.Version, Assert.IsType<string>(review.Approval)));
            var approved = await GetAsync<JsonObject>(client, $"{path}/revisions/{revision.Id}/recipient");
            Assert.Equal(before, await Revisions.HomepageAsync(visitor));
            if (before is not null) Assert.False(JsonNode.DeepEquals(approved, JsonNode.Parse(before)));

            var current = await GetAsync<HomepageState>(client, path + "/revisions/homepage");
            var published = await PostAsync<HomepageState>(client, $"{path}/revisions/{revision.Id}/homepage",
                new { expectedPublication = current.PublicationId });
            Assert.Equal(revision.Id, published.RevisionId);
            before = await visitor.GetStringAsync("/v1/public/resume", Token);
            Assert.True(JsonNode.DeepEquals(approved, JsonNode.Parse(before)));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SampleCreationLeavesAnExistingWorkspaceAlone(bool hasProfile)
    {
        using var client = Accounts.Client(host);
        var owner = await new Operations(host).Register(client);
        var root = $"/v1/workspaces/{owner.Workspace}";
        if (hasProfile)
            await PostAsync<SavedProfile>(client, root + "/profile", new ProfileEdit(Guid.NewGuid(), Guid.NewGuid(), 0,
                RecordKind.About, [new("displayName", "Existing name", Visibility.Eligible)]));
        else
            await PostAsync<DraftReference>(client, root + "/resumes",
                new CreateDraft(Guid.NewGuid(), "Existing draft", null, [], ["Existing wording"]));
        using var rejected = await client.PostAsJsonAsync(root + "/resumes/sample", new { }, Token);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        var profile = await GetAsync<ProfilesController.Page>(client, root + "/profile");
        var drafts = await GetAsync<DraftsController.Page>(client, root + "/resumes");
        if (hasProfile)
        {
            Assert.Equal("Existing name", Assert.Single(Assert.Single(profile.Entries).Fields).Value);
            Assert.Empty(drafts.Drafts);
        }
        else
        {
            Assert.Equal("Existing draft", Assert.Single(drafts.Drafts).Title);
            Assert.Empty(profile.Entries);
        }
    }

    private static async Task<T> PostAsync<T>(HttpClient client, string path, object value)
    {
        using var response = await client.PostAsJsonAsync(path, value, Web, Token);
        response.EnsureSuccessStatusCode();
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>(Web, Token));
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string path) =>
        Assert.IsType<T>(await client.GetFromJsonAsync<T>(path, Web, Token));
}
