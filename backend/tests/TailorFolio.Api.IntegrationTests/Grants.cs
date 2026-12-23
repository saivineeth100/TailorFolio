using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Profiles;
using TailorFolio.Domain.Matching;
using TailorFolio.Domain.Profiles;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class Grants(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly Operations accounts = new(host);

    [Fact]
    public async Task SearchRechecksConsentAndNeverCountsNotesOrUnapprovedFieldPairs()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        using var scope = host.Services.CreateScope();
        var profiles = scope.ServiceProvider.GetRequiredService<IProfiles>();
        var jobs = scope.ServiceProvider.GetRequiredService<IMatchingContext>();
        var grants = scope.ServiceProvider.GetRequiredService<IGrants>();
        var search = scope.ServiceProvider.GetRequiredService<IEvidenceSearch>();
        var job = new Job(Guid.NewGuid(), "Search", "Engineer", new(2026, 12, 19), null, null, []);
        Assert.Equal(1, (await jobs.SaveJobAsync(owner, new(Guid.NewGuid(), 0, job), Token)).Version);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var twin = Guid.NewGuid();
        ProfileEdit Edit(Guid id, int version, string note) => new(Guid.NewGuid(), id, version, RecordKind.Project,
            [new("overview", "Tuned PostgreSQL queries", Visibility.Eligible),
             new("name", "Dashboard", Visibility.Eligible), new("notes", note)], ManualOnly: id == twin);
        foreach (var id in new[] { first, second, twin })
            Assert.NotNull((await profiles.SaveAsync(owner, Edit(id, 0, "Budget"), Token)).Saved);

        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        Permission Read(Guid id, string key) => new("search_evidence", id, key, Application: job.Id);
        var grant = await grants.ApproveAsync(owner, new(Guid.NewGuid(), "search", expires,
            [Read(first, "overview"), Read(second, "name"), Read(twin, "overview")]), Token);
        var caller = new Delegation(owner with { Client = "search" }, grant!.Id, 1, expires, ["evidence.search"]);
        var query = new SearchRequest(1, [new("PostgreSQL", Priority.Required, RequirementSetting.HandsOn),
            new("Budget", Priority.Required, RequirementSetting.Any)]);
        var result = await search.SearchAsync(caller, job.Id, query, Token);
        Assert.Equal(first, Assert.Single(result!.Assessments[0].Matches).Record);
        Assert.Empty(result.Assessments[1].Matches);
        Assert.NotNull((await profiles.SaveAsync(owner, Edit(first, 1, "Changed"), Token)).Saved);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(result),
            System.Text.Json.JsonSerializer.Serialize(await search.SearchAsync(caller, job.Id, query, Token)));

        var tag = new Term(Guid.NewGuid(), "PostgreSQL", ["Postgres"]);
        var vocabulary = new Vocabulary([tag], [new(first, tag.Id, Approval.Entered)]);
        Assert.Equal(1, (await jobs.ApplyAsync(owner, new(Guid.NewGuid(), 0, vocabulary), Token)).Version);
        var setting = new Evidence(first, EvidenceSetting.PaidWork, [], [], false);
        Assert.Equal(1, (await jobs.SaveEvidenceAsync(owner, new(Guid.NewGuid(), 0, setting), Token)).Version);
        var strict = new SearchRequest(1, [new("Postgres", Priority.Required, RequirementSetting.Work)],
            new(Strict: true, All: [tag.Id]));
        Assert.Empty((await search.SearchAsync(caller, job.Id, strict, Token))!.Assessments[0].Matches);
        var extended = await grants.ApproveAsync(owner, new(Guid.NewGuid(), "search", expires,
            [Read(first, "overview"), Read(first, "tags"), Read(first, "setting")]), Token);
        var withMetadata = caller with { Grant = extended!.Id };
        Command[] metadata = [new(Read(first, "tags")), new(Read(first, "setting"))];
        Assert.False(await grants.AllowsAsync(caller, metadata, Token));
        Assert.True(await grants.AllowsAsync(withMetadata, metadata, Token));
        var allowed = await search.SearchAsync(withMetadata, job.Id, strict, Token);
        var alias = Assert.Single(allowed!.Assessments[0].Matches);
        Assert.Equal(EvidenceStatus.Supported, alias.Status);
        Assert.Contains("alias", alias.Reason);

        var path = $"/v1/workspaces/{owner.Workspace}/context/jobs/{job.Id}/evidence/search";
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        using var response = await client.PostAsJsonAsync(path, query, options, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var web = await response.Content.ReadFromJsonAsync<SearchResult>(options, Token);
        Assert.Equal(2, web!.Assessments[0].Matches.Length);
        Assert.Empty(web.Assessments[1].Matches);
        using var other = Accounts.Client(host);
        await accounts.Register(other);
        using var denied = await other.PostAsJsonAsync(path, query, options, Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);

        Assert.Null(await search.SearchAsync(caller with { Scopes = [] }, job.Id, query, Token));
        Assert.Equal(2, (await jobs.SaveJobAsync(owner, new(Guid.NewGuid(), 1,
            job with { ExcludedRecords = [first] }), Token)).Version);
        Assert.Null(await search.SearchAsync(caller, job.Id, query, Token));
        query = query with { DescriptionVersion = 2 };
        Assert.Empty((await search.SearchAsync(caller, job.Id, query, Token))!.Assessments[0].Matches);
        Assert.True(await grants.RevokeAsync(owner, grant.Id, Token));
        Assert.Null(await search.SearchAsync(caller, job.Id, query, Token));
    }

    [Fact]
    public async Task OnlyOwnerCanApproveAndRevokeAndDeniedBatchesNeverDispatch()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}/grants";
        var move = new Permission("edit_resume", Guid.NewGuid(), "position");
        var consent = new Consent(Guid.NewGuid(), "editor-client", DateTimeOffset.UtcNow.AddMinutes(5), [move]);
        using var invalid = await client.PostAsJsonAsync(path, consent with { Permissions = [new("unlock")] }, Token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        using var signed = await client.PostAsJsonAsync(path, consent, Token);
        Assert.Equal(HttpStatusCode.OK, signed.StatusCode);
        var grant = await signed.Content.ReadFromJsonAsync<Grant>(Token);
        Assert.NotNull(grant);
        using var changed = await client.PostAsJsonAsync(path, consent with { Client = "other" }, Token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, changed.StatusCode);
        var resource = path + "/" + grant.Id;
        using var other = Accounts.Client(host);
        await accounts.Register(other);
        using var denied = await other.DeleteAsync(resource, Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var scope = host.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IGrants>();
        var caller = new Delegation(owner with { Client = consent.Client }, grant.Id, 1, consent.Expires, ["drafts.arrange"]);
        var defaults = scope.ServiceProvider.GetRequiredService<IOperations>();
        var batch = new Batch(Guid.NewGuid(), 0, [new("paper", "letter")]);
        Assert.Equal("NOT_FOUND", (await defaults.ExecuteAsync(caller.Owner, batch, Token)).Error);
        Assert.Null(await defaults.ReadAsync(caller.Owner, Token));
        Assert.Null(await store.ApproveAsync(caller.Owner, consent, Token));
        Assert.False(await store.RevokeAsync(caller.Owner, grant.Id, Token));
        var dispatched = 0;
        Task Write(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            dispatched++;
            return Task.CompletedTask;
        }
        Assert.False(await store.ExecuteAsync(caller, [new(move), new(move, Locked: true)], Write, Token));
        Assert.False(await store.ExecuteAsync(caller, [new(move), new(new("unlock"))], Write, Token));
        Assert.Equal(0, dispatched);
        Assert.True(await store.ExecuteAsync(caller, [new(move)], Write, Token));
        Assert.Equal(1, dispatched);
        using var revoked = await client.DeleteAsync(resource, Token);
        Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        Assert.False(await store.AllowsAsync(caller, [new(move)], Token));
        using var replay = await client.PostAsJsonAsync(path, consent, Token);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.NotNull((await replay.Content.ReadFromJsonAsync<Grant>(Token))!.Revoked);
        var list = await client.GetFromJsonAsync<Grant[]>(path, Token);
        var current = Assert.Single(list!);
        Assert.Equal(2, current.Version);
        Assert.NotNull(current.Revoked);
    }

    [Fact]
    public async Task FiltersCurrentFieldsAfterJobExclusionPrivacyAndRoleChanges()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        using var scope = host.Services.CreateScope();
        var profiles = scope.ServiceProvider.GetRequiredService<IProfiles>();
        var jobs = scope.ServiceProvider.GetRequiredService<IMatchingContext>();
        var grants = scope.ServiceProvider.GetRequiredService<IGrants>();
        var job = new Job(Guid.NewGuid(), "Synthetic", "Engineer", new DateOnly(2026, 1, 1), null, null, []);
        var id = Guid.NewGuid();
        var edit = new ProfileEdit(Guid.NewGuid(), id, 0, RecordKind.About,
            [new("summary", "Public", Visibility.Eligible), new("headline", "Hidden", Visibility.Hidden)]);
        Assert.NotNull((await profiles.SaveAsync(owner, edit, Token)).Saved);
        Assert.Equal(1, (await jobs.SaveJobAsync(owner, new(Guid.NewGuid(), 0, job), Token)).Version);
        var read = new Permission("search_evidence", id, "summary", Application: job.Id);
        var hidden = read with { Field = "headline" };
        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        var grant = await grants.ApproveAsync(owner, new(Guid.NewGuid(), "search", expires, [read, hidden, Permission.Catalog]), Token);
        Assert.NotNull(grant);
        var caller = new Delegation(owner with { Client = "search" }, grant.Id, 1, expires, ["evidence.search", "catalog.read"]);
        Assert.Equal(read, Assert.Single(await grants.FilterAsync(caller, [new(read), new(hidden)], Token)).Permission);
        Assert.Equal(2, (await jobs.SaveJobAsync(owner, new(Guid.NewGuid(), 1, job with { ExcludedRecords = [id] }), Token)).Version);
        Assert.False(await grants.AllowsAsync(caller, [new(read)], Token));
        Assert.Equal(3, (await jobs.SaveJobAsync(owner, new(Guid.NewGuid(), 2, job), Token)).Version);
        Assert.True(await grants.AllowsAsync(caller, [new(read)], Token));
        Assert.NotNull((await profiles.SaveAsync(owner, edit with
        {
            ExpectedVersion = 1,
            RequestId = Guid.NewGuid(),
            ManualOnly = true
        }, Token)).Saved);
        Assert.False(await grants.AllowsAsync(caller, [new(read)], Token));
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = await users.FindByIdAsync(owner.Actor);
        Assert.NotNull(user);
        Assert.True((await users.RemoveFromRoleAsync(user, "User")).Succeeded);
        Assert.False(await grants.AllowsAsync(caller, [new(Permission.Catalog)], Token));
    }
}
