using System.Collections.Immutable;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Profiles;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Identity;
using TailorFolio.ResumeEngine.Designs;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class DocumentPreview(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter<RecordKind>(), new JsonStringEnumConverter<Visibility>() }
    };

    [Fact]
    public async Task PreviewResolvesAcceptedVersionsAndRechecksLiveVisibilityWithoutExposingPrivateMetadata()
    {
        var accounts = new Operations(host);
        using var editor = Accounts.Client(host);
        using var stranger = Accounts.Client(host);
        var owner = await accounts.Register(editor);
        await accounts.Register(stranger);
        var root = $"/v1/workspaces/{owner.Workspace}";
        var project = Guid.NewGuid();
        ProfileEdit Profile(int expected, bool restrict) => new(Guid.NewGuid(), project, expected, RecordKind.Project,
        [
            new("name", "Sample project", Visibility.Eligible),
            new("overview", restrict ? "New factual wording for review" : "Accepted overview", Visibility.Eligible),
            new("purpose", "Previously visible canary", restrict ? Visibility.Private : Visibility.Eligible),
            new("caption", "Demo label", restrict ? Visibility.Hidden : Visibility.Eligible),
            new("links", "https://example.invalid/demo", Visibility.Eligible),
            new("technologies", "Manual owner canary", Visibility.Eligible, ManualOnly: true),
            new("context", "Private matching canary", Visibility.Eligible),
            new("notes", "Private notes canary")
        ]);
        await PostAsync<SavedProfile>(editor, $"{root}/profile", Profile(0, false));
        var draft = await PostAsync<DraftReference>(editor, $"{root}/resumes",
            new CreateDraft(Guid.NewGuid(), "Private draft title", null,
                [new(project, 1, ["name", "overview", "purpose", "caption", "links", "technologies", "context"])], []));
        var path = $"{root}/resumes/{draft.Id}";
        var selected = await GetAsync<DraftSnapshot>(editor, path);
        var item = Guid.Parse(selected.Fields[0].Target.Item.Value);
        var edited = await PostAsync<DraftReference>(editor, $"{path}/commands",
            new EditDraft(Guid.NewGuid(), draft.Version,
                [new("replace", item, "overview", "Reviewed draft wording"), new("lock", item, "overview")]));

        var document = new DraftDesignDocument(1, "doc",
        [
            new("doc", "document", 1, [new("page")]),
            new("page", "page-layout", 1, [new("article")]),
            new("article", "project-record", 1, [new("purpose"), new("demo")]) { Item = item, Placement = "private-placement-id" },
            new("purpose", "text", 1, []) { Fields = ImmutableDictionary<string, string>.Empty.Add("text", "purpose") },
            new("demo", "link", 1, [])
            {
                LinkKey = "links", Fields = ImmutableDictionary<string, string>.Empty.Add("label", "caption")
            }
        ], [])
        {
            Captions = [new("private-placement-id", "overview", "Placement-specific wording")]
        };
        var version = await PostAsync<DraftDesignVersion>(editor, $"{path}/design",
            new SaveDraftDesign(Guid.NewGuid(), edited.Version, document));
        var ownerResult = await GetAsync<DraftDocumentPreview>(editor, $"{path}/design/preview");
        Assert.Equal(version, ownerResult.Reference);
        var preview = Assert.IsType<TailorFolio.ResumeEngine.Documents.DocumentPreview>(ownerResult.Resolution.Preview);
        Assert.Contains("Manual owner canary", JsonSerializer.Serialize(preview.Owner), StringComparison.Ordinal);
        Assert.Contains(preview.OwnerReferences, reference => reference.Source?.Field.Record.Value == project.ToString() &&
            reference.Source.Field.Key.Value == "overview" && reference.Locked);
        using var response = await editor.GetAsync($"{path}/design/preview/recipient", Token);
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        var before = await response.Content.ReadAsStringAsync(Token);
        Assert.Contains("Placement-specific wording", before, StringComparison.Ordinal);
        Assert.Contains("Previously visible canary", before, StringComparison.Ordinal);
        Assert.Contains("Demo label", before, StringComparison.Ordinal);
        using var payload = JsonDocument.Parse(before);
        var destination = Assert.Single(payload.RootElement.GetProperty("destinations").EnumerateArray());
        Assert.Equal("https://example.invalid/demo", destination.GetProperty("destination").GetString());
        Assert.Equal(new[] { "destination", "handle" }, destination.EnumerateObject()
            .Select(field => field.Name).Order(StringComparer.Ordinal));
        foreach (var secret in new[] { "Manual owner canary", "Private notes canary", "Private matching canary",
            "Private draft title", "private-placement-id", project.ToString(), item.ToString(), "OwnerReferences", "Diagnostics" })
            Assert.DoesNotContain(secret, before, StringComparison.OrdinalIgnoreCase);

        await PostAsync<SavedProfile>(editor, $"{root}/profile", Profile(1, true));
        using var afterResponse = await editor.GetAsync($"{path}/design/preview/recipient", Token);
        afterResponse.EnsureSuccessStatusCode();
        var after = await afterResponse.Content.ReadAsStringAsync(Token);
        Assert.Contains("Placement-specific wording", after, StringComparison.Ordinal);
        foreach (var secret in new[] { "Previously visible canary", "Demo label", "https://example.invalid/demo",
            "New factual wording for review", "Reviewed draft wording" })
            Assert.DoesNotContain(secret, after, StringComparison.Ordinal);
        var reopened = await GetAsync<DraftDocumentPreview>(editor, $"{path}/design/preview");
        Assert.Equal(version, reopened.Reference);
        var reopenedPreview = Assert.IsType<TailorFolio.ResumeEngine.Documents.DocumentPreview>(reopened.Resolution.Preview);
        Assert.Contains(reopenedPreview.Diagnostics, issue => issue.Code == "SOURCE_CHANGED" && issue.Field?.Key.Value == "overview");
        Assert.Contains(reopenedPreview.Diagnostics, issue => issue.Code == "SOURCE_UNAVAILABLE" && issue.Field?.Key.Value == "purpose");
        using var denied = await stranger.GetAsync($"{path}/design/preview/recipient", Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountContext>();
        await using var tx = await db.Database.BeginTransactionAsync(Token);
        await db.SetOwnerAsync(owner.Actor, Token);
        Assert.Empty(await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" FROM "ResumeDistributions" WHERE "WorkspaceId" = {owner.Workspace}
            """).ToArrayAsync(Token));
    }

    private static async Task<T> PostAsync<T>(HttpClient client, string path, object input)
    {
        using var response = await client.PostAsJsonAsync(path, input, Web, Token);
        response.EnsureSuccessStatusCode();
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>(Web, Token));
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string path) =>
        Assert.IsType<T>(await client.GetFromJsonAsync<T>(path, Web, Token));
}
