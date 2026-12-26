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
        Converters = { new JsonStringEnumConverter<RecordKind>(), new JsonStringEnumConverter<Visibility>() }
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

    private static async Task<T> PostAsync<T>(HttpClient client, string path, object request)
    {
        using var response = await client.PostAsJsonAsync(path, request, Web, Token);
        response.EnsureSuccessStatusCode();
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>(Token));
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string path) =>
        Assert.IsType<T>(await client.GetFromJsonAsync<T>(path, Token));

    private static async Task StatusAsync(HttpClient client, string path, object request, HttpStatusCode status)
    {
        using var response = await client.PostAsJsonAsync(path, request, Web, Token);
        Assert.Equal(status, response.StatusCode);
    }
}
