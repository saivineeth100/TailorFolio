using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Profiles;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class Profiles(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly Operations accounts = new(host);

    private async Task<Owner> RegisterAsync()
    {
        using var client = Accounts.Client(host);
        return await accounts.Register(client);
    }

    private static ProfileEdit Create(RecordKind kind, params ProfileField[] fields) =>
        new(Guid.NewGuid(), Guid.NewGuid(), 0, kind, fields);

    [Fact]
    public async Task EditorHttpRequiresOwnerAndVersionAndReplaysSaves()
    {
        using var client = Accounts.Client(host);
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}/profile";
        var edit = new
        {
            requestId = Guid.NewGuid(),
            id = Guid.NewGuid(),
            expectedVersion = 0,
            kind = "Education",
            manualOnly = true,
            fields = new[] { new { key = "credential", value = "Degree", visibility = "Hidden", manualOnly = true } }
        };
        for (var i = 0; i < 2; i++)
        {
            using var save = await client.PostAsJsonAsync(path, edit, Token);
            Assert.Equal(HttpStatusCode.OK, save.StatusCode);
            Assert.Equal(new SavedProfile(edit.id, 1), await save.Content.ReadFromJsonAsync<SavedProfile>(Token));
        }
        var page = await client.GetFromJsonAsync<JsonElement>(path, Token);
        Assert.Equal(owner.Actor, page.GetProperty("ownerId").GetString());
        var entry = Assert.Single(page.GetProperty("entries").EnumerateArray());
        Assert.True(entry.GetProperty("manualOnly").GetBoolean());
        var field = Assert.Single(entry.GetProperty("fields").EnumerateArray());
        Assert.Equal("Hidden", field.GetProperty("visibility").GetString());
        Assert.True(field.GetProperty("manualOnly").GetBoolean());
        var tail = await client.GetFromJsonAsync<JsonElement>($"{path}?after={edit.id}", Token);
        Assert.Empty(tail.GetProperty("entries").EnumerateArray());
        using var stale = await client.PostAsJsonAsync(path, edit with { requestId = Guid.NewGuid() }, Token);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using var other = Accounts.Client(host);
        await accounts.Register(other);
        using var denied = await other.GetAsync(path, Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var write = await other.PostAsJsonAsync(path, edit, Token);
        Assert.Equal(HttpStatusCode.NotFound, write.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var invalid = await client.PostAsJsonAsync(path, edit, Token);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task IncompleteStudentReopensWithExactDatesAndPurposeFilters()
    {
        var student = await RegisterAsync();
        var other = await RegisterAsync();
        var project = Create(RecordKind.Project, new ProfileField("name", "Prototype", Visibility.Eligible),
            new("custom.caption", "Caption", Visibility.Eligible, true, "Subtitle", true),
            new("overview", "Hidden", Visibility.Hidden), new("notes", "Private"));
        var education = Create(RecordKind.Education, new ProfileField("end", "2028"));
        using (var first = host.Services.CreateScope())
        {
            var profiles = first.ServiceProvider.GetRequiredService<IProfiles>();
            foreach (var edit in new[] { project, education, Create(RecordKind.About, new ProfileField("displayName", "Student")),
                Create(RecordKind.Contact, new ProfileField("email", "student@example.invalid")) })
                Assert.Equal(new SavedProfile(edit.Id, 1), (await profiles.SaveAsync(student, edit, Token)).Saved);
        }

        using var second = host.Services.CreateScope();
        var store = second.ServiceProvider.GetRequiredService<IProfiles>();
        var page = await store.ReadAsync(student, ProfileView.Editor, null, Token);
        Assert.NotNull(page);
        Assert.Equal(4, page.Count);
        Assert.DoesNotContain(page, e => e.Kind == RecordKind.Employment);
        Assert.Equal("2028", Assert.Single(page.Single(e => e.Id == education.Id).Fields).Value);
        var selected = Assert.Single((await store.ReadAsync(student, ProfileView.Selection, null, Token))!);
        Assert.Equal(["custom.caption", "name"], selected.Fields.Select(f => f.Key));
        Assert.Equal(project.Fields[1], selected.Fields[0]);
        var matching = Assert.Single((await store.ReadAsync(student, ProfileView.AssistedMatching, null, Token))!);
        Assert.Equal("name", Assert.Single(matching.Fields).Key);
        Assert.Throws<ArgumentException>(() => matching.Source(new FieldKey("notes")));
        Assert.Empty((await store.ReadAsync(other, ProfileView.Editor, null, Token))!);
        Assert.Null(await store.RevisionAsync(other, project.Id, 1, Token));
        var forged = other with { Workspace = student.Workspace };
        Assert.Null(await store.ReadAsync(forged, ProfileView.Editor, null, Token));
        Assert.Equal("NOT_FOUND", (await store.SaveAsync(forged, project, Token)).Error);
        Assert.Null(await store.ReadAsync(student with { Client = "mcp" }, ProfileView.Editor, null, Token));
        Assert.Equal("INVALID_PARENT", (await store.SaveAsync(other,
            Create(RecordKind.Contribution) with { ParentId = project.Id }, Token)).Error);

        var db = second.ServiceProvider.GetRequiredService<AccountContext>();
        await using var tx = await db.Database.BeginTransactionAsync(Token);
        await db.SetOwnerAsync(other.Actor, Token);
        Assert.Empty(await db.Database.SqlQueryRaw<Guid>("SELECT \"Id\" FROM \"ProfileFields\"").ToListAsync(Token));
        var denied = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("DELETE FROM \"ProfileVersions\" WHERE false", Token));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, denied.SqlState);
    }

    [Fact]
    public async Task TwelveAchievementsRetainIdentityAndHistoryAcrossCompetingEdits()
    {
        var owner = await RegisterAsync();
        await using var db = accounts.Independent();
        await using var rival = accounts.Independent();
        var store = new ProfileStore(db, TimeProvider.System);
        var second = new ProfileStore(rival, TimeProvider.System);
        var role = Create(RecordKind.Employment, new ProfileField("start", "2022-05"), new("ongoing", "true"));
        Assert.NotNull((await store.SaveAsync(owner, role, Token)).Saved);
        var bullets = Enumerable.Range(1, 12).Select(i => Create(RecordKind.Achievement,
            new ProfileField("text", $"Achievement {i}", Visibility.Eligible)) with
        { ParentId = role.Id }).ToArray();
        foreach (var bullet in bullets) Assert.NotNull((await store.SaveAsync(owner, bullet, Token)).Saved);
        var original = bullets[0];
        var change = original with { RequestId = Guid.NewGuid(), ExpectedVersion = 1, Fields = [new("text", "Revised")] };
        var race = await Task.WhenAll(store.SaveAsync(owner, change, Token),
            second.SaveAsync(owner, change with { RequestId = Guid.NewGuid() }, Token));
        Assert.Single(race, r => r.Saved == new SavedProfile(original.Id, 2));
        Assert.Single(race, r => r.Error == "VERSION_MISMATCH");
        Assert.Equal(new SavedProfile(original.Id, 1), (await store.SaveAsync(owner, original, Token)).Saved);
        Assert.Equal("KEY_REUSED", (await store.SaveAsync(owner, original with { Fields = [] }, Token)).Error);
        var current = await second.ReadAsync(owner, ProfileView.Editor, null, Token);
        Assert.NotNull(current);
        Assert.Equal(12, current.Count(e => e.ParentId == role.Id));
        var revised = current.Single(e => e.Id == original.Id);
        var source = revised.Source(new FieldKey("text"));
        Assert.Equal(2, source.Version);
        Assert.Equal(original.Id.ToString(), source.Field.Record.Value);
        var history = await second.RevisionAsync(owner, original.Id, 1, Token);
        Assert.NotNull(history);
        Assert.Equal(original.Fields[0], Assert.Single(history.Fields));
        Assert.Equal(11, (await store.ReadAsync(owner, ProfileView.AssistedMatching, null, Token))!.Count);
        var restricted = role with { ExpectedVersion = 1, RequestId = Guid.NewGuid(), ManualOnly = true };
        Assert.NotNull((await store.SaveAsync(owner, restricted, Token)).Saved);
        Assert.Empty((await second.ReadAsync(owner, ProfileView.AssistedMatching, null, Token))!);
        Assert.Equal(11, (await second.ReadAsync(owner, ProfileView.Selection, null, Token))!.Count);
    }

    [Fact]
    public async Task AllFamiliesRoundTripAndInvalidWritesLeaveNoVersion()
    {
        var owner = await RegisterAsync();
        await using var db = accounts.Independent();
        var store = new ProfileStore(db, TimeProvider.System);
        foreach (var kind in Enum.GetValues<RecordKind>())
        {
            var edit = Create(kind, new ProfileField("context", "Partial")) with { ManualOnly = true };
            Assert.NotNull((await store.SaveAsync(owner, edit, Token)).Saved);
        }
        var invalid = Create(RecordKind.Certification, new ProfileField("issued", "2026"), new("expiry", "2025"));
        Assert.Equal("INVALID_FIELD", (await store.SaveAsync(owner, invalid, Token)).Error);
        Assert.Null(await store.RevisionAsync(owner, invalid.Id, 1, Token));
        var entries = await store.ReadAsync(owner, ProfileView.Editor, null, Token);
        Assert.NotNull(entries);
        Assert.Equal(Enum.GetValues<RecordKind>(), entries.Select(e => e.Kind).Order());
        var rest = await store.ReadAsync(owner, ProfileView.Editor, entries[0].Id, Token);
        Assert.NotNull(rest);
        Assert.Equal(entries.Skip(1).Select(e => e.Id), rest.Select(e => e.Id));
        await db.UserRoles.Where(r => r.UserId == owner.Actor).ExecuteDeleteAsync(Token);
        Assert.Null(await store.ReadAsync(owner, ProfileView.Editor, null, Token));
        Assert.Equal("NOT_FOUND", (await store.SaveAsync(owner, Create(RecordKind.Custom), Token)).Error);
    }
}
