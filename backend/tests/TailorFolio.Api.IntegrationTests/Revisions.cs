using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Engagement;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Profiles;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Distribution;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Engagement;
using TailorFolio.Persistence.Profiles;
using TailorFolio.Public.Measurement;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class Revisions(IntegrationHost host)
{
    private const string OldFact = "Reduced build time by 28%";
    private const string CorrectedFact = "Reduced build time by 26%";
    private const string HiddenText = "synthetic-hidden-wording";
    private const string HiddenCaption = "synthetic-unplaced-caption";
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter<RecordKind>(), new JsonStringEnumConverter<Visibility>(), new JsonStringEnumConverter<LinkDelivery>(),
            new JsonStringEnumConverter<MeasurementSignals>(), new JsonStringEnumConverter<MeasurementStatus>(),
            new JsonStringEnumConverter<EngagementClass>(), new JsonStringEnumConverter<EngagementCoverage>() }
    };
    private readonly Operations accounts = new(host);

    [Fact]
    public async Task RevisionNamesArePrivateAndCannotOverwriteAnotherOwnersOrStaleChanges()
    {
        using var client = Accounts.Client(host);
        var fixture = await PrepareAsync(client);
        var review = await PostAsync<RevisionReview>(client, $"{fixture.Revisions}/review", new ReviewRevision());
        var request = new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval!)
        {
            Name = "  Private application  "
        };
        var revision = await PostAsync<RevisionSummary>(client, fixture.Revisions, request);
        Assert.Equal("Private application", revision.Name);
        var path = $"{fixture.Revisions}/{revision.Id}";
        var before = await client.GetStringAsync($"{path}/recipient", Token);
        Assert.DoesNotContain("Private application", before);
        var rename = new RenameRevision(revision.Name, "Interview copy");
        var updated = await PostAsync<RevisionSummary>(client, $"{path}/name", rename);
        Assert.Equal(revision with { Name = rename.Name }, updated);
        Assert.Equal(updated, await PostAsync<RevisionSummary>(client, $"{path}/name", rename));
        Assert.Equal(updated, Assert.Single(await GetAsync<RevisionSummary[]>(client, fixture.Revisions)));
        await ExpectAsync(client, $"{path}/name", rename with { Name = "Stale" }, HttpStatusCode.PreconditionFailed);
        await ExpectAsync(client, $"{path}/name", new RenameRevision(updated.Name, new string('x', IDraftRevisions.MaxNameLength + 1)),
            HttpStatusCode.UnprocessableEntity);
        using var other = Accounts.Client(host);
        var foreign = await PrepareAsync(other);
        var clear = new RenameRevision(updated.Name, null);
        await ExpectAsync(other, $"{foreign.Revisions}/{revision.Id}/name", clear, HttpStatusCode.NotFound);
        Assert.Null((await PostAsync<RevisionSummary>(client, $"{path}/name", clear)).Name);
        Assert.Equal(before, await client.GetStringAsync($"{path}/recipient", Token));
    }

    [Fact]
    public async Task HomepageRequiresAdminOwnershipAndPublishesOnlyFrozenRecipientContent()
    {
        using var client = Accounts.Client(host);
        var fixture = await PrepareAsync(client);
        var review = await PostAsync<RevisionReview>(client, $"{fixture.Revisions}/review", new ReviewRevision());
        var revision = await PostAsync<RevisionSummary>(client, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval!));
        var publish = $"{fixture.Revisions}/{revision.Id}/homepage";
        var initial = new { expectedPublication = (Guid?)null };
        await ExpectAsync(client, publish, initial, HttpStatusCode.Forbidden);
        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(fixture.Owner.Actor))!, "Admin")).Succeeded);
        using var visitor = Accounts.Client(host);
        var other = await PrepareAsync(visitor);
        await ExpectAsync(client, $"{other.Revisions}/{revision.Id}/homepage", initial, HttpStatusCode.Conflict);
        var current = await GetAsync<HomepageState>(client, $"{fixture.Revisions}/homepage");
        var request = new { expectedPublication = current.PublicationId };
        var published = await PostAsync<HomepageState>(client, publish, request);
        Assert.Equal(revision.Id, published.RevisionId);
        Assert.NotNull(published.PublicationId);
        await ExpectAsync(client, publish, request, HttpStatusCode.Conflict);
        Assert.Equal(published, await GetAsync<HomepageState>(client, $"{fixture.Revisions}/homepage"));
        using var anonymous = Accounts.Client(host);
        var page = await anonymous.GetStringAsync("/v1/public/resume", Token);
        Assert.Contains(OldFact, page);
        Assert.DoesNotContain(HiddenText, page);
        Assert.DoesNotContain(fixture.Draft.Id.ToString(), page);
    }

    [Fact]
    public async Task SharedFrontendServesOnlyTheFrozenBundleEvenWithAnOwnerCookie()
    {
        using var owner = Accounts.Client(host);
        using var visitor = Accounts.Client(host);
        var fixture = await PrepareAsync(owner);
        var review = await PostAsync<RevisionReview>(owner, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var revision = await PostAsync<RevisionSummary>(owner, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var endpoint = $"{fixture.Workspace}/distributions";
        var share = await PostAsync<DistributionReference>(owner, endpoint,
            new CreateDistribution(Guid.NewGuid(), revision.Id, DateTimeOffset.UtcNow.AddDays(1)));
        Assert.NotNull(share.SharePath);
        var url = $"/v1/public/shares/{share.SharePath[3..]}";
        var expected = await owner.GetStringAsync($"{fixture.Revisions}/{revision.Id}/recipient", Token);
        var homepage = await HomepageAsync(visitor);
        Assert.Equal(homepage, await HomepageAsync(owner));
        using var denied = await visitor.GetAsync($"{fixture.Workspace}/profile", Token);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        foreach (var session in new[] { visitor, owner })
        {
            using var response = await session.GetAsync(url, Token);
            response.EnsureSuccessStatusCode();
            Assert.True(response.Headers.CacheControl?.NoStore);
            var content = await response.Content.ReadAsStringAsync(Token);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(content)));
            Assert.DoesNotContain(HiddenText, content);
            Assert.DoesNotContain(HiddenCaption, content);
        }

        using var withdrawal = await owner.DeleteAsync($"{endpoint}/{share.Id}", Token);
        withdrawal.EnsureSuccessStatusCode();
        foreach (var session in new[] { visitor, owner })
        {
            using var unavailable = await session.GetAsync(url, Token);
            Assert.Equal(HttpStatusCode.NotFound, unavailable.StatusCode);
            Assert.True(unavailable.Headers.CacheControl?.NoStore);
            Assert.Equal(homepage, await HomepageAsync(session));
        }
    }

    [Fact]
    public async Task FreezeIndexesAcceptedSourcesAndRestoresAnIndependentCopyAfterCorrection()
    {
        using var client = Accounts.Client(host);
        var fixture = await PrepareAsync(client);
        var review = await PostAsync<RevisionReview>(client, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var request = new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval);
        var first = await PostAsync<RevisionSummary>(client, fixture.Revisions, request);
        Assert.Equal(1, first.Number);
        var firstPath = $"{fixture.Revisions}/{first.Id}";
        var approved = await client.GetStringAsync($"{firstPath}/recipient", Token);
        Assert.Contains(OldFact, approved);
        Assert.DoesNotContain(HiddenText, approved);
        Assert.DoesNotContain(HiddenCaption, approved);
        Assert.DoesNotContain(fixture.Record.ToString(), approved);
        Assert.DoesNotContain(fixture.Draft.Id.ToString(), approved);
        Assert.DoesNotContain("main-project", approved);
        Assert.DoesNotContain("restoration", approved);
        Assert.Contains("https://example.test/project", approved);
        var frozen = JsonSerializer.Deserialize<RevisionBundle>(approved, Web);
        Assert.NotNull(frozen);
        Assert.Equal(new StylePaper(PaperSize.Letter), frozen.Document.Page[StyleToken.Paper]);

        await PostAsync<SavedProfile>(client, $"{fixture.Workspace}/profile", Project(fixture.Record, 1, CorrectedFact));
        Assert.Equal(first, await PostAsync<RevisionSummary>(client, fixture.Revisions, request));
        await ExpectAsync(client, fixture.Revisions, request with { Approval = new string('0', 64) }, HttpStatusCode.Conflict);
        await ExpectAsync(client, fixture.Revisions, request with { RequestId = Guid.NewGuid() }, HttpStatusCode.PreconditionFailed);
        Assert.Contains("SOURCE_CHANGED",
            (await PostAsync<RevisionReview>(client, $"{fixture.Revisions}/review", new ReviewRevision())).Diagnostics.Select(issue => issue.Code));

        var designPath = $"{fixture.Workspace}/resumes/{fixture.Draft.Id}/design";
        var originalDesign = await GetAsync<DraftDesignSnapshot>(client, designPath);
        var active = await PostAsync<DraftDesignVersion>(client, designPath, new SaveDraftDesign(Guid.NewGuid(),
            originalDesign.Reference.DraftVersion, originalDesign.Design with { PageOverrides = null }));
        var restore = new RestoreRevision(Guid.NewGuid(), "Restored privately");
        var restored = await PostAsync<DraftReference>(client, $"{firstPath}/restore", restore);
        var restoredPath = $"{fixture.Workspace}/resumes/{restored.Id}";
        var restoredDraft = await GetAsync<DraftSnapshot>(client, restoredPath);
        Assert.Equal(fixture.Draft.Id, restoredDraft.Draft.Parent);
        Assert.Equal(first.DraftVersion, restoredDraft.Draft.ParentVersion);
        Assert.Equal(fixture.Record, Assert.Single(restoredDraft.Preferences!.Pinned));
        var restoredField = Assert.Single(restoredDraft.Fields, field => field.Target.Key.Value == "overview");
        Assert.Equal(OldFact, restoredField.Text);
        Assert.Equal(CorrectedFact, restoredField.Review?.Text);
        Assert.True(restoredField.Locked);
        Assert.NotEqual(fixture.Item.ToString(), restoredField.Target.Item.Value);
        Assert.Equal(HiddenText, Assert.Single(restoredDraft.Fields, field => field.Source is null).Text);
        Assert.True(Assert.Single(restoredDraft.Fields, field => field.Target.Key.Value == "role").Hidden);
        var restoredDesign = await GetAsync<DraftDesignSnapshot>(client, $"{restoredPath}/design");
        Assert.Equal(new StylePaper(PaperSize.Letter), restoredDesign.Design.PageOverrides?[StyleToken.Paper]);
        var caption = Assert.Single(restoredDesign.Design.Captions);
        Assert.Equal(HiddenCaption, caption.Text);
        Assert.True(caption.Hidden && caption.Locked);
        Assert.NotEqual("spare-project", caption.Placement);
        Assert.Equal(caption.Placement, Assert.Single(restoredDesign.Design.Nodes,
            node => node.Id == Assert.Single(restoredDesign.Design.Unplaced)).Placement);
        Assert.Equal(restored, await PostAsync<DraftReference>(client, $"{firstPath}/restore", restore));

        var corrected = await PostAsync<DraftReference>(client, $"{fixture.Workspace}/resumes/{fixture.Draft.Id}/commands",
            new EditDraft(Guid.NewGuid(), active.DraftVersion, [new("adopt-source", fixture.Item, "overview", SourceVersion: 2)]));
        var nextReview = await PostAsync<RevisionReview>(client, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(nextReview.Approval);
        var second = await PostAsync<RevisionSummary>(client, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), corrected.Version, nextReview.Reference.Version, nextReview.Approval));
        Assert.Equal(2, second.Number);
        Assert.Contains(CorrectedFact, await client.GetStringAsync($"{fixture.Revisions}/{second.Id}/recipient", Token));
        Assert.Equal(approved, await client.GetStringAsync($"{firstPath}/recipient", Token));
        var history = await GetAsync<RevisionSummary[]>(client, fixture.Revisions);
        Assert.Equal(new[] { second, first }, history);

        var impact = await GetAsync<RevisionImpact[]>(client, $"{fixture.Workspace}/profile/{fixture.Record}/revision-impact");
        Assert.Equal(1, Assert.Single(Assert.Single(impact, hit => hit.Revision == first).Sources, field => field.Field == "overview").Version);
        Assert.Equal(2, Assert.Single(Assert.Single(impact, hit => hit.Revision == second).Sources, field => field.Field == "overview").Version);
        var firstSources = Assert.Single(impact, hit => hit.Revision == first).Sources;
        Assert.True(Assert.Single(firstSources, field => field.Field == "links").Recipient);
        Assert.False(Assert.Single(firstSources, field => field.Field == "role").Recipient);

        await PostAsync<SavedProfile>(client, $"{fixture.Workspace}/profile", Project(fixture.Record, 2, CorrectedFact, Visibility.Hidden));
        await ExpectAsync(client, $"{firstPath}/restore", restore with { RequestId = Guid.NewGuid() }, HttpStatusCode.UnprocessableEntity);
        Assert.Equal(approved, await client.GetStringAsync($"{firstPath}/recipient", Token));

        using var stranger = Accounts.Client(host);
        await accounts.Register(stranger);
        await ExpectAsync(stranger, $"{firstPath}/restore", restore, HttpStatusCode.NotFound);
        using var denied = await stranger.GetAsync($"{firstPath}/recipient", Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var deniedImpact = await stranger.GetAsync($"{fixture.Workspace}/profile/{fixture.Record}/revision-impact", Token);
        Assert.Equal(HttpStatusCode.NotFound, deniedImpact.StatusCode);
        using var anonymous = Accounts.Client(host);
        using var unauthenticated = await anonymous.GetAsync($"{firstPath}/recipient", Token);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

        await using var db = accounts.Independent();
        Assert.Equal(0, await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM "ResumeRevisions" WHERE "Id" = {first.Id}
            """).SingleAsync(Token));
        await using var tx = await db.Database.BeginTransactionAsync(Token);
        await db.SetOwnerAsync(fixture.Owner.Actor, Token);
        Assert.True(await db.Database.SqlQuery<bool>($"""
            SELECT NOT has_table_privilege('public."ResumeRevisions"', 'DELETE')
                AND bool_and(has_column_privilege(attrelid, attnum, 'UPDATE') = (attname = 'Name')) AS "Value"
            FROM pg_attribute
            WHERE attrelid = 'public."ResumeRevisions"'::regclass AND attnum > 0 AND NOT attisdropped
            """).SingleAsync(Token));
    }

    [Fact]
    public async Task PreviewsAnUpgradeAndRestoresAFrozenSelectionWithoutChangingTheApprovedBundle()
    {
        using var client = Accounts.Client(host);
        var fixture = await PrepareAsync(client);
        var review = await PostAsync<RevisionReview>(client, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var first = await PostAsync<RevisionSummary>(client, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var revision = $"{fixture.Revisions}/{first.Id}";
        var approved = await client.GetStringAsync($"{revision}/recipient", Token);
        var original = await client.GetStringAsync($"{fixture.Workspace}/resumes/{fixture.Draft.Id}/design", Token);

        var plan = await PostAsync<RevisionRestorePreview>(client, $"{revision}/restore-preview", new PreviewRevisionRestore());
        Assert.Null(plan.Issue);
        Assert.Equal(new[] { "main", "spare" }, plan.Changes.Select(change => change.Node));
        Assert.All(plan.Changes, change =>
        {
            Assert.Equal(1, change.From.Version);
            Assert.Equal(2, change.To.Version);
            Assert.NotNull(change.AddedLink);
        });
        var unavailable = new[] { new RevisionComponentRepair("main", 99) };
        var blocked = await PostAsync<RevisionRestorePreview>(client, $"{revision}/restore-preview", new PreviewRevisionRestore(Repairs: unavailable));
        var issue = Assert.IsType<RevisionRestoreIssue>(blocked.Issue);
        Assert.Equal("COMPONENT_UNAVAILABLE", issue.Code);
        Assert.Equal("main", issue.Node);
        Assert.Equal(99, issue.Component?.Version);
        var repaired = await PostAsync<RevisionRestorePreview>(client, $"{revision}/restore-preview",
            new PreviewRevisionRestore(UpgradeComponents: false, Repairs: [new("main", 2)]));
        Assert.Null(repaired.Issue);
        Assert.Equal(2, Assert.Single(repaired.Changes).To.Version);
        var request = new RestoreRevision(Guid.NewGuid(), "Upgraded copy") { UpgradeComponents = true };
        await ExpectAsync(client, $"{revision}/restore", request with { Repairs = unavailable }, HttpStatusCode.UnprocessableEntity);
        using (var missing = await client.GetAsync($"{fixture.Workspace}/resumes/{request.RequestId}", Token))
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var next = Project(fixture.Record, 1, OldFact);
        var nextFields = next.Fields.Select(field => field.Key == "links"
            ? field with { Value = "https://example.test/project\nhttps://example.test/added-later" } : field).ToArray();
        await PostAsync<SavedProfile>(client, $"{fixture.Workspace}/profile", next with { Fields = nextFields });
        var restored = await PostAsync<DraftReference>(client, $"{revision}/restore", request);
        Assert.Equal(restored, await PostAsync<DraftReference>(client, $"{revision}/restore", request));
        await ExpectAsync(client, $"{revision}/restore", request with { UpgradeComponents = false }, HttpStatusCode.Conflict);
        var copy = $"{fixture.Workspace}/resumes/{restored.Id}";
        var design = await GetAsync<DraftDesignSnapshot>(client, $"{copy}/design");
        Assert.Equal(2, design.Design.Nodes.Count(node => node is { Component: "project-record", ComponentVersion: 2 }));
        Assert.Equal(2, design.Design.Nodes.Count(node => node is { Component: "link", ComponentVersion: 2, LinkKey: "links" }));
        Assert.True(Assert.Single(design.Design.Captions).Hidden);
        var restoredReview = await PostAsync<RevisionReview>(client, $"{copy}/revisions/review", new ReviewRevision());
        var restoredBundle = Assert.IsType<RevisionBundle>(restoredReview.Recipient);
        Assert.Equal("https://example.test/project", Assert.Single(restoredBundle.Document.Destinations).Destination);
        Assert.DoesNotContain(HiddenCaption, JsonSerializer.Serialize(restoredBundle), StringComparison.Ordinal);
        Assert.Equal(approved, await client.GetStringAsync($"{revision}/recipient", Token));
        Assert.Equal(original, await client.GetStringAsync($"{fixture.Workspace}/resumes/{fixture.Draft.Id}/design", Token));

        using var stranger = Accounts.Client(host);
        await accounts.Register(stranger);
        await ExpectAsync(stranger, $"{revision}/restore-preview", new PreviewRevisionRestore(), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ReviewBindsManualApprovalAndTheExactSavedDesign()
    {
        using var client = Accounts.Client(host);
        var fixture = await PrepareAsync(client, manualOnly: true);
        var reviewPath = $"{fixture.Revisions}/review";
        var original = await PostAsync<RevisionReview>(client, reviewPath, new ReviewRevision());
        Assert.NotNull(original.Approval);
        Assert.DoesNotContain(OldFact, JsonSerializer.Serialize(original.Recipient));
        Assert.Contains(original.Diagnostics, issue => issue.Code == "RECIPIENT_APPROVAL_REQUIRED");

        var approval = new RevisionField(fixture.Item, "overview");
        var expanded = await PostAsync<RevisionReview>(client, reviewPath, new ReviewRevision([approval]));
        Assert.NotNull(expanded.Approval);
        Assert.Contains(OldFact, JsonSerializer.Serialize(expanded.Recipient));
        var request = new FreezeRevision(Guid.NewGuid(), expanded.Reference.DraftVersion, expanded.Reference.Version,
            original.Approval, [approval]);
        await ExpectAsync(client, fixture.Revisions, request, HttpStatusCode.PreconditionFailed);
        var hidden = await PostAsync<RevisionReview>(client, reviewPath, new ReviewRevision([new(fixture.Item, "role")]));
        Assert.Null(hidden.Approval);
        Assert.Equal("INVALID_MANUAL_APPROVAL", hidden.Error);

        var designPath = $"{fixture.Workspace}/resumes/{fixture.Draft.Id}/design";
        var current = await GetAsync<DraftDesignSnapshot>(client, designPath);
        var changed = await PostAsync<DraftDesignVersion>(client, designPath, new SaveDraftDesign(Guid.NewGuid(),
            current.Reference.DraftVersion, current.Design with { PageOverrides = null }));
        await ExpectAsync(client, fixture.Revisions, request with { Approval = expanded.Approval }, HttpStatusCode.PreconditionFailed);
        var latest = await PostAsync<RevisionReview>(client, reviewPath, new ReviewRevision([approval]));
        Assert.Equal(changed, latest.Reference);
        Assert.NotNull(latest.Approval);
        var saved = await PostAsync<RevisionSummary>(client, fixture.Revisions, request with
        {
            Approval = latest.Approval,
            ExpectedDraftVersion = changed.DraftVersion,
            ExpectedDesignVersion = changed.Version
        });
        var bundle = await GetAsync<RevisionBundle>(client, $"{fixture.Revisions}/{saved.Id}/recipient");
        Assert.Equal(new StylePaper(PaperSize.A4), bundle.Document.Page[StyleToken.Paper]);
        Assert.Contains(OldFact, JsonSerializer.Serialize(bundle));
    }

    [Fact]
    public async Task FreezeSerializesWithCorrectionAndIdenticalRetriesOnIndependentConnections()
    {
        using var client = Accounts.Client(host);
        var fixture = await PrepareAsync(client);
        var review = await PostAsync<RevisionReview>(client, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var request = new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval);
        await using var firstDb = accounts.Independent();
        await using var secondDb = accounts.Independent();
        await using var profileDb = accounts.Independent();
        var first = new DraftStore(firstDb, TimeProvider.System);
        var retry = new DraftStore(secondDb, TimeProvider.System);
        var profile = new ProfileStore(profileDb, TimeProvider.System);
        var firstSave = first.FreezeAsync(fixture.Owner, fixture.Draft.Id, request, Token);
        var repeat = retry.FreezeAsync(fixture.Owner, fixture.Draft.Id, request, Token);
        var correction = profile.SaveAsync(fixture.Owner, Project(fixture.Record, 1, CorrectedFact), Token);
        Assert.NotNull((await correction).Saved);
        var saved = await firstSave;
        Assert.Equal(saved, await repeat);
        var history = await GetAsync<RevisionSummary[]>(client, fixture.Revisions);
        if (saved.Saved is { } revision)
        {
            Assert.Equal(revision, Assert.Single(history));
            Assert.Contains(OldFact, await client.GetStringAsync($"{fixture.Revisions}/{revision.Id}/recipient", Token));
        }
        else
        {
            Assert.Equal("SOURCE_CHANGED", saved.Error);
            Assert.Empty(history);
        }
    }

    [Fact]
    public async Task ShareCursorResolvesTiedExpiriesWithinTheRevision()
    {
        using var client = Accounts.Client(host);
        var fixture = await PrepareAsync(client);
        var review = await PostAsync<RevisionReview>(client, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(client, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var endpoint = $"{fixture.Workspace}/distributions";
        var list = $"{endpoint}?revision={frozen.Id}";
        var expires = DateTimeOffset.UtcNow.AddHours(1);
        for (var i = 0; i < 51; i++)
            await PostAsync<DistributionReference>(client, endpoint,
                new CreateDistribution(Guid.NewGuid(), frozen.Id, expires, PrivateExport: i == 0));
        var first = await GetAsync<DistributionReference[]>(client, list);
        Assert.Equal(50, first.Length);
        var last = Assert.Single(await GetAsync<DistributionReference[]>(client, $"{list}&after={first[^1].Id}"));
        Assert.DoesNotContain(first, share => share.Id == last.Id);
        Assert.Single(first.Append(last), share => share.SharePath.Length == 0);
        using var withdrawn = await client.DeleteAsync($"{endpoint}/{last.Id}", Token);
        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        using var invalid = await client.GetAsync($"{list}&after={Guid.NewGuid()}", Token);
        Assert.Equal(HttpStatusCode.NotFound, invalid.StatusCode);
    }

    [Fact]
    public async Task MeasurementIsOptionalAndDisablementInvalidatesCollectionWithoutWithdrawingDelivery()
    {
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true"));
        using var editor = Accounts.Client(app);
        var fixture = await PrepareAsync(editor);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var endpoint = $"{fixture.Workspace}/distributions";
        var expires = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());
        var defaultRequest = new CreateDistribution(Guid.NewGuid(), frozen.Id, expires);
        var defaultShare = await PostAsync<DistributionReference>(editor, endpoint, defaultRequest);
        var defaultState = await editor.GetFromJsonAsync<MeasurementState>($"{endpoint}/{defaultShare.Id}/measurement", Web, Token);
        Assert.Equal(new(MeasurementSignals.None, null, 1, MeasurementStatus.Off, null), defaultState);

        var request = defaultRequest with { RequestId = Guid.NewGuid(), Measurement = MeasurementSignals.WebActivity };
        await ExpectAsync(editor, endpoint, request with { PrivateExport = true }, HttpStatusCode.UnprocessableEntity);
        var share = await PostAsync<DistributionReference>(editor, endpoint, request);
        Assert.Equal(share, await PostAsync<DistributionReference>(editor, endpoint, request));
        await ExpectAsync(editor, endpoint, request with { Measurement = MeasurementSignals.None }, HttpStatusCode.Conflict);

        var url = $"{endpoint}/{share.Id}/measurement";
        var state = await editor.GetFromJsonAsync<MeasurementState>(url, Web, Token);
        Assert.Equal(new(MeasurementSignals.WebActivity, 3, 1, MeasurementStatus.Requested, null), state);
        using var scope = app.Services.CreateScope();
        var gate = scope.ServiceProvider.GetRequiredService<IMeasurementEligibility>();
        var context = new MeasurementContext(share.Id, frozen.Id, 3, 1, MeasurementSurface.Web,
            MeasurementSignals.WebActivity, true, true, true, false, DateTimeOffset.UtcNow);
        var reference = share.SharePath[3..];
        Assert.Equal(new MeasurementRetention(expires, expires), await gate.CheckAsync(reference, context, Token));
        Assert.Null(await gate.CheckAsync(reference, context with { ChoiceSatisfied = false }, Token));
        Assert.Null(await gate.CheckAsync(reference, context with { Distribution = defaultShare.Id }, Token));
        Assert.Null(await gate.CheckAsync(reference, context with { Revision = Guid.NewGuid() }, Token));
        Assert.Null(await gate.CheckAsync(reference, context with { PolicyVersion = 2 }, Token));
        using (var retired = host.Services.CreateScope())
            Assert.Null(await retired.ServiceProvider.GetRequiredService<IMeasurementEligibility>().CheckAsync(reference, context, Token));

        using var anonymous = Accounts.Client(app);
        using var denied = await anonymous.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var foreign = Accounts.Client(app);
        await accounts.Register(foreign);
        using var deniedWrite = await foreign.DeleteAsync(url, Token);
        Assert.Equal(HttpStatusCode.NotFound, deniedWrite.StatusCode);

        var before = await anonymous.GetStringAsync(share.SharePath, Token);
        using var disabledResponse = await editor.DeleteAsync(url, Token);
        disabledResponse.EnsureSuccessStatusCode();
        var disabled = Assert.IsType<MeasurementState>(await disabledResponse.Content.ReadFromJsonAsync<MeasurementState>(Web, Token));
        Assert.Equal(MeasurementStatus.Disabled, disabled.Status);
        Assert.Equal(2, disabled.CollectionVersion);
        Assert.NotNull(disabled.DisabledAt);
        using var retry = await editor.DeleteAsync(url, Token);
        Assert.Equal(disabled, await retry.Content.ReadFromJsonAsync<MeasurementState>(Web, Token));
        Assert.Null(await gate.CheckAsync(reference, context, Token));
        Assert.Null(await gate.CheckAsync(reference, context with { CollectionVersion = 2 }, Token));
        Assert.Equal(before, await anonymous.GetStringAsync(share.SharePath, Token));
        Assert.Equal(share, await PostAsync<DistributionReference>(editor, endpoint, request));
        Assert.Equal(disabled, await editor.GetFromJsonAsync<MeasurementState>(url, Web, Token));

        var second = await PostAsync<DistributionReference>(editor, endpoint, request with { RequestId = Guid.NewGuid() });
        Assert.NotNull(await gate.CheckAsync(second.SharePath[3..], context with { Distribution = second.Id }, Token));
        using var revoke = await editor.DeleteAsync($"{endpoint}/{second.Id}", Token);
        revoke.EnsureSuccessStatusCode();
        Assert.Null(await gate.CheckAsync(second.SharePath[3..], context with { Distribution = second.Id }, Token));
    }

    [Fact]
    public async Task WebMeasurementChoiceRequiresALiveShareAndAnUnexpiredNotice()
    {
        var clock = new MeasurementTime(DateTimeOffset.UtcNow);
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true")
            .ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var editor = Accounts.Client(app);
        var fixture = await PrepareAsync(editor);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var endpoint = $"{fixture.Workspace}/distributions";
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, clock.Now.AddHours(1),
            Measurement: MeasurementSignals.WebActivity);
        var share = await PostAsync<DistributionReference>(editor, endpoint, request);
        var other = await PostAsync<DistributionReference>(editor, endpoint, request with { RequestId = Guid.NewGuid() });
        var off = await PostAsync<DistributionReference>(editor, endpoint,
            request with { RequestId = Guid.NewGuid(), Measurement = MeasurementSignals.None });
        var reference = share.SharePath[3..];
        var url = $"/v1/public/shares/{reference}/measurement";
        using var anonymous = Accounts.Client(app);
        using var offNotice = await anonymous.GetAsync($"/v1/public/shares/{off.SharePath[3..]}/measurement", Token);
        Assert.Equal(HttpStatusCode.NotFound, offNotice.StatusCode);

        using var noticeResponse = await anonymous.GetAsync(url, Token);
        noticeResponse.EnsureSuccessStatusCode();
        Assert.True(noticeResponse.Headers.CacheControl?.NoStore);
        Assert.Contains("no-referrer", noticeResponse.Headers.GetValues("Referrer-Policy"));
        Assert.False(noticeResponse.Headers.Contains("Set-Cookie"));
        var notice = Assert.IsType<WebMeasurementNotice>(await noticeResponse.Content.ReadFromJsonAsync<WebMeasurementNotice>(Web, Token));
        Assert.Equal(clock.Now.AddMinutes(5), notice.ExpiresAt);
        var choice = new WebMeasurementChoice(notice.Challenge, true);
        await ExpectAsync(anonymous, url, choice with { Accepted = false }, HttpStatusCode.NoContent);
        await ExpectAsync(anonymous, url, choice with { Challenge = null }, HttpStatusCode.NotFound);
        await ExpectAsync(anonymous, $"/v1/public/shares/{other.SharePath[3..]}/measurement", choice, HttpStatusCode.NotFound);

        using var acceptedResponse = await anonymous.PostAsJsonAsync(url, choice, Web, Token);
        acceptedResponse.EnsureSuccessStatusCode();
        Assert.True(acceptedResponse.Headers.CacheControl?.NoStore);
        Assert.False(acceptedResponse.Headers.Contains("Set-Cookie"));
        var consent = Assert.IsType<WebMeasurementConsent>(await acceptedResponse.Content.ReadFromJsonAsync<WebMeasurementConsent>(Web, Token));
        Assert.Equal(clock.Now.AddMinutes(30), consent.ExpiresAt);
        await using var scope = app.Services.CreateAsyncScope();
        var contexts = scope.ServiceProvider.GetRequiredService<WebMeasurementContexts>();
        var verified = Assert.IsType<WebNavigationConsent>(await contexts.VerifyAsync(reference, consent.Proof, Token));
        Assert.Equal(share.Id, verified.Scope.Distribution);
        Assert.Equal(frozen.Id, verified.Scope.Revision);
        Assert.Equal(3, verified.Scope.PolicyVersion);
        Assert.Null(await contexts.VerifyAsync(reference, notice.Challenge, Token));
        Assert.Null(await contexts.VerifyAsync(reference, consent.Proof + "!", Token));
        Assert.Null(await contexts.VerifyAsync(other.SharePath[3..], consent.Proof, Token));
        var retry = await PostAsync<WebMeasurementConsent>(anonymous, url, choice);
        Assert.Equal(verified, await contexts.VerifyAsync(reference, retry.Proof, Token));

        clock.Now = notice.ExpiresAt;
        await ExpectAsync(anonymous, url, choice, HttpStatusCode.NotFound);
        Assert.Equal(verified, await contexts.VerifyAsync(reference, consent.Proof, Token));
        clock.Now = consent.ExpiresAt;
        Assert.Null(await contexts.VerifyAsync(reference, consent.Proof, Token));

        var fresh = await GetAsync<WebMeasurementNotice>(anonymous, url);
        consent = await PostAsync<WebMeasurementConsent>(anonymous, url, new WebMeasurementChoice(fresh.Challenge, true));
        var before = await anonymous.GetStringAsync(share.SharePath, Token);
        using var disabled = await editor.DeleteAsync($"{endpoint}/{share.Id}/measurement", Token);
        disabled.EnsureSuccessStatusCode();
        Assert.Null(await contexts.VerifyAsync(reference, consent.Proof, Token));
        await ExpectAsync(anonymous, url, new WebMeasurementChoice(fresh.Challenge, true), HttpStatusCode.NotFound);
        using var withdrawnNotice = await anonymous.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.NotFound, withdrawnNotice.StatusCode);
        Assert.Equal(before, await anonymous.GetStringAsync(share.SharePath, Token));
    }

    [Fact]
    public async Task WebPageRequestsRequireConsentDeduplicateAndExpire()
    {
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true"));
        using var editor = Accounts.Client(app);
        using var anonymous = Accounts.Client(app);
        var fixture = await PrepareAsync(editor);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var endpoint = $"{fixture.Workspace}/distributions";
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, DateTimeOffset.UtcNow.AddHours(1),
            Measurement: MeasurementSignals.WebActivity);
        var share = await PostAsync<DistributionReference>(editor, endpoint, request);
        var other = await PostAsync<DistributionReference>(editor, endpoint, request with { RequestId = Guid.NewGuid() });
        var reference = share.SharePath[3..];
        var url = $"/v1/public/shares/{reference}/measurement";
        var intake = $"{url}/page-request";
        var bundle = await anonymous.GetStringAsync(share.SharePath, Token);
        var offer = await GetAsync<WebMeasurementNotice>(anonymous, url);
        await ExpectAsync(anonymous, intake, new WebMeasurementSignal(offer.Challenge), HttpStatusCode.NotFound);

        var operations = new Operations(host);
        await using var admin = operations.Independent("postgres");
        var observations = admin.Database.SqlQuery<DateTimeOffset>($"""
            SELECT "ObservedAt" AS "Value" FROM "WebPageRequests" WHERE "Distribution" = {share.Id}
            """);
        Assert.Empty(await observations.ToListAsync(Token));

        var consent = await PostAsync<WebMeasurementConsent>(anonymous, url, new WebMeasurementChoice(offer.Challenge, true));
        var signal = new WebMeasurementSignal(consent.Proof);
        Assert.Empty(await observations.ToListAsync(Token));
        await ExpectAsync(anonymous, $"/v1/public/shares/{other.SharePath[3..]}/measurement/page-request",
            signal, HttpStatusCode.NotFound);
        var earliest = DateTimeOffset.UtcNow.AddMilliseconds(-1);
        await Task.WhenAll(
            ExpectAsync(anonymous, intake, signal, HttpStatusCode.NoContent),
            ExpectAsync(anonymous, intake, signal, HttpStatusCode.NoContent));
        using var replay = await anonymous.PostAsJsonAsync(intake, signal, Web, Token);
        Assert.Equal(HttpStatusCode.NoContent, replay.StatusCode);
        Assert.False(replay.Headers.Contains("X-TailorFolio-Pixel"));
        var observed = Assert.Single(await observations.ToListAsync(Token));
        Assert.InRange(observed, earliest, DateTimeOffset.UtcNow);
        var retention = await admin.Database.SqlQuery<DateTimeOffset>($"""
            SELECT "DetailUntil" AS "Value" FROM "WebPageRequests" WHERE "Distribution" = {share.Id}
            """).SingleAsync(Token);
        Assert.Equal(share.ExpiresAt, retention);

        using var scope = app.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<WebMeasurementContexts>();
        var unused = await GetAsync<WebMeasurementNotice>(anonymous, url);
        var unusedConsent = await PostAsync<WebMeasurementConsent>(anonymous, url, new WebMeasurementChoice(unused.Challenge, true));
        var stale = Assert.IsType<WebNavigationConsent>(await service.VerifyAsync(reference, unusedConsent.Proof, Token));
        using var disabled = await editor.DeleteAsync($"{endpoint}/{share.Id}/measurement", Token);
        disabled.EnsureSuccessStatusCode();
        await ExpectAsync(anonymous, intake, new WebMeasurementSignal(unusedConsent.Proof), HttpStatusCode.NotFound);
        Assert.Null(await scope.ServiceProvider.GetRequiredService<IWebMeasurementRequests>().RecordAsync(reference, stale, Token));
        Assert.Equal(observed, await observations.SingleAsync(Token));
        Assert.Equal(bundle, await anonymous.GetStringAsync(share.SharePath, Token));

        await using var worker = operations.Independent("tailorfolio_worker");
        var cleanup = new MeasurementCleanup(worker, TimeProvider.System);
        await cleanup.RemoveExpiredAsync(Token);
        Assert.Equal(observed, await observations.SingleAsync(Token));
        await admin.Database.ExecuteSqlAsync($"""
            UPDATE "WebPageRequests" SET "ObservedAt" = now() - interval '2 hours',
                "DetailUntil" = now() - interval '1 hour' WHERE "Distribution" = {share.Id}
            """, Token);
        await cleanup.RemoveExpiredAsync(Token);
        Assert.Empty(await observations.ToListAsync(Token));
    }

    [Fact]
    public async Task WebVisibilityRequiresAnEligibleRecordedNavigationAndKeepsItsFirstTime()
    {
        var clock = new MeasurementTime(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true")
            .ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var editor = Accounts.Client(app);
        using var anonymous = Accounts.Client(app);
        var fixture = await PrepareAsync(editor);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var endpoint = $"{fixture.Workspace}/distributions";
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, clock.Now.AddHours(1),
            Measurement: MeasurementSignals.WebActivity);
        var share = await PostAsync<DistributionReference>(editor, endpoint, request);
        var other = await PostAsync<DistributionReference>(editor, endpoint, request with { RequestId = Guid.NewGuid() });
        var url = $"/v1/public/shares/{share.SharePath[3..]}/measurement";
        var visibility = url + "/page-visible";
        var offer = await GetAsync<WebMeasurementNotice>(anonymous, url);
        var consent = await PostAsync<WebMeasurementConsent>(anonymous, url, new WebMeasurementChoice(offer.Challenge, true));
        var signal = new WebMeasurementSignal(consent.Proof);

        await ExpectAsync(anonymous, visibility, signal, HttpStatusCode.NotFound);
        await ExpectAsync(anonymous, url + "/page-request", signal, HttpStatusCode.NoContent);
        await ExpectAsync(anonymous, visibility, signal, HttpStatusCode.NotFound);
        clock.Now = clock.Now.AddMilliseconds(999);
        await ExpectAsync(anonymous, visibility, signal, HttpStatusCode.NotFound);

        clock.Now = clock.Now.AddMilliseconds(1);
        var firstVisible = clock.Now;
        await Task.WhenAll(
            ExpectAsync(anonymous, visibility, signal, HttpStatusCode.NoContent),
            ExpectAsync(anonymous, visibility, signal, HttpStatusCode.NoContent));
        await ExpectAsync(anonymous, $"/v1/public/shares/{other.SharePath[3..]}/measurement/page-visible",
            signal, HttpStatusCode.NotFound);

        clock.Now = clock.Now.AddMinutes(1);
        await ExpectAsync(anonymous, visibility, signal, HttpStatusCode.NoContent);
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<WebMeasurementContexts>();
        var stale = Assert.IsType<WebNavigationConsent>(await context.VerifyAsync(share.SharePath[3..], consent.Proof, Token));
        // A share scope alone cannot read a recipient's observation.
        var operations = new Operations(host);
        await using (var recipient = operations.Independent())
        await using (var tx = await recipient.Database.BeginTransactionAsync(Token))
        {
            await recipient.Database.ExecuteSqlAsync(
                $"SELECT set_config('app.share_ref', {share.SharePath[3..]}, true)", Token);
            var scoped = recipient.Database.SqlQuery<DateTimeOffset?>($"""
                SELECT "VisibleAt" AS "Value" FROM "WebPageRequests" WHERE "Distribution" = {share.Id}
                """);
            Assert.Empty(await scoped.ToListAsync(Token));
            await recipient.Database.ExecuteSqlAsync(
                $"SELECT set_config('app.web_navigation', {stale.Navigation.ToString()}, true)", Token);
            Assert.Equal(firstVisible, await scoped.SingleAsync(Token));
        }

        using var disabled = await editor.DeleteAsync($"{endpoint}/{share.Id}/measurement", Token);
        disabled.EnsureSuccessStatusCode();
        await ExpectAsync(anonymous, visibility, signal, HttpStatusCode.NotFound);
        Assert.False(await scope.ServiceProvider.GetRequiredService<IWebMeasurementRequests>()
            .RecordVisibilityAsync(share.SharePath[3..], stale, Token));

        await using var admin = operations.Independent("postgres");
        var observed = await admin.Database.SqlQuery<DateTimeOffset?>($"""
            SELECT "VisibleAt" AS "Value" FROM "WebPageRequests" WHERE "Distribution" = {share.Id}
            """).SingleAsync(Token);
        Assert.Equal(firstVisible, observed);
    }

    [Fact]
    public async Task WebSessionsReuseEligibleReloadsAndExpireFromTheLastAcceptedRequest()
    {
        var clock = new MeasurementTime(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true")
            .ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var editor = Accounts.Client(app);
        using var anonymous = Accounts.Client(app);
        var fixture = await PrepareAsync(editor);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var shares = $"{fixture.Workspace}/distributions";
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, clock.Now.AddHours(3),
            Measurement: MeasurementSignals.WebActivity);
        var share = await PostAsync<DistributionReference>(editor, shares, request);
        var other = await PostAsync<DistributionReference>(editor, shares, request with { RequestId = Guid.NewGuid() });
        var url = $"/v1/public/shares/{share.SharePath[3..]}/measurement";
        var otherUrl = $"/v1/public/shares/{other.SharePath[3..]}/measurement";

        async Task<WebMeasurementConsent> Accept(string path, string? session = null)
        {
            var notice = await GetAsync<WebMeasurementNotice>(anonymous, path);
            return await PostAsync<WebMeasurementConsent>(anonymous, path,
                new WebMeasurementChoice(notice.Challenge, true, session));
        }

        async Task<(string Handle, DateTimeOffset Expires)> Record(string path, WebMeasurementConsent consent)
        {
            using var response = await anonymous.PostAsJsonAsync(path + "/page-request",
                new WebMeasurementSignal(consent.Proof), Web, Token);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.False(response.Headers.Contains("Set-Cookie"));
            return (Assert.Single(response.Headers.GetValues("X-TailorFolio-Session")),
                DateTimeOffset.Parse(Assert.Single(response.Headers.GetValues("X-TailorFolio-Session-Expires")),
                    System.Globalization.CultureInfo.InvariantCulture));
        }

        var firstConsent = await Accept(url);
        var first = await Record(url, firstConsent);
        Assert.Equal(clock.Now.AddMinutes(30), first.Expires);
        clock.Now = first.Expires.AddMinutes(-1);
        var duplicate = await Record(url, firstConsent);
        Assert.Equal(first.Expires, duplicate.Expires);

        var reload = await Record(url, await Accept(url, first.Handle));
        Assert.Equal(clock.Now.AddMinutes(30), reload.Expires);
        clock.Now = first.Expires.AddMinutes(1);
        var secondReload = await Record(url, await Accept(url, reload.Handle));
        Assert.Equal(clock.Now.AddMinutes(30), secondReload.Expires);
        await Record(otherUrl, await Accept(otherUrl, secondReload.Handle));

        clock.Now = secondReload.Expires.AddSeconds(-1);
        var delayed = await Accept(url, secondReload.Handle);
        clock.Now = secondReload.Expires;
        await Record(url, delayed);

        var operations = new Operations(host);
        await using var admin = operations.Independent("postgres");
        var sessionIds = await admin.Database.SqlQuery<Guid?>($"""
            SELECT "Session" AS "Value" FROM "WebPageRequests" WHERE "Distribution" = {share.Id}
            ORDER BY "ObservedAt"
            """).ToListAsync(Token);
        Assert.Equal(4, sessionIds.Count);
        Assert.All(sessionIds, id => Assert.NotNull(id));
        Assert.Equal(sessionIds[0], sessionIds[1]);
        Assert.Equal(sessionIds[0], sessionIds[2]);
        Assert.NotEqual(sessionIds[0], sessionIds[3]);
        var otherSession = await admin.Database.SqlQuery<Guid?>($"""
            SELECT "Session" AS "Value" FROM "WebPageRequests" WHERE "Distribution" = {other.Id}
            """).SingleAsync(Token);
        Assert.NotNull(otherSession);
        Assert.NotEqual(sessionIds[0], otherSession);
    }

    [Fact]
    public async Task WebPixelIsCorrelatedOnlyForAnEligibleNonPrefetchedImageRequest()
    {
        var clock = new MeasurementTime(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true")
            .UseSetting("Measurement:WebPixelEnabled", "true")
            .ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var editor = Accounts.Client(app);
        using var anonymous = Accounts.Client(app);
        var fixture = await PrepareAsync(editor);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var shares = $"{fixture.Workspace}/distributions";
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, clock.Now.AddHours(1),
            Measurement: MeasurementSignals.WebActivity);
        var share = await PostAsync<DistributionReference>(editor, shares, request);
        var other = await PostAsync<DistributionReference>(editor, shares, request with { RequestId = Guid.NewGuid() });
        var url = $"/v1/public/shares/{share.SharePath[3..]}/measurement";
        var otherPixel = $"/v1/public/shares/{other.SharePath[3..]}/measurement/pixel";

        async Task<(string Pixel, WebMeasurementConsent Consent)> PreparePixel()
        {
            var notice = await GetAsync<WebMeasurementNotice>(anonymous, url);
            Assert.Contains("small image request", notice.Notice);
            var consent = await PostAsync<WebMeasurementConsent>(anonymous, url, new WebMeasurementChoice(notice.Challenge, true));
            using var page = await anonymous.PostAsJsonAsync(url + "/page-request", new WebMeasurementSignal(consent.Proof), Web, Token);
            Assert.Equal(HttpStatusCode.NoContent, page.StatusCode);
            return (Assert.Single(page.Headers.GetValues("X-TailorFolio-Pixel")), consent);
        }

        async Task<byte[]> ReadPixel(HttpMethod method, string path, string? token, bool prefetch = false)
        {
            using var image = new HttpRequestMessage(method, path);
            if (token is not null) image.Headers.Add("X-TailorFolio-Pixel", token);
            if (prefetch) image.Headers.Add("Sec-Purpose", "prefetch");
            using var response = await anonymous.SendAsync(image, Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/gif", response.Content.Headers.ContentType?.MediaType);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.False(response.Headers.Contains("Set-Cookie"));
            return await response.Content.ReadAsByteArrayAsync(Token);
        }

        await using var admin = new Operations(host).Independent("postgres");
        var observed = admin.Database.SqlQuery<DateTimeOffset?>($"""
            SELECT "PixelAt" AS "Value" FROM "WebPageRequests" WHERE "Distribution" = {share.Id} ORDER BY "ObservedAt"
            """);
        var first = await PreparePixel();
        var image = await ReadPixel(HttpMethod.Get, url + "/pixel", null);
        Assert.NotEmpty(image);
        Assert.Equal(image, await ReadPixel(HttpMethod.Get, otherPixel, first.Pixel));
        Assert.Equal(image, await ReadPixel(HttpMethod.Get, url + "/pixel", first.Consent.Proof));
        Assert.Equal(image, await ReadPixel(HttpMethod.Get, url + "/pixel", first.Pixel, prefetch: true));
        Assert.Empty(await ReadPixel(HttpMethod.Head, url + "/pixel", first.Pixel));
        Assert.Null(await observed.SingleAsync(Token));

        clock.Now = clock.Now.AddSeconds(1);
        var firstPixelAt = clock.Now;
        await Task.WhenAll(
            ReadPixel(HttpMethod.Get, url + "/pixel", first.Pixel),
            ReadPixel(HttpMethod.Get, url + "/pixel", first.Pixel));
        clock.Now = clock.Now.AddSeconds(1);
        Assert.Equal(image, await ReadPixel(HttpMethod.Get, url + "/pixel", first.Pixel));
        Assert.Equal(firstPixelAt, await observed.SingleAsync(Token));

        var second = await PreparePixel();
        clock.Now = clock.Now.AddMinutes(5);
        using var replay = await anonymous.PostAsJsonAsync(url + "/page-request",
            new WebMeasurementSignal(second.Consent.Proof), Web, Token);
        Assert.Equal(HttpStatusCode.NoContent, replay.StatusCode);
        Assert.False(replay.Headers.Contains("X-TailorFolio-Pixel"));
        Assert.Equal(image, await ReadPixel(HttpMethod.Get, url + "/pixel", second.Pixel));

        var third = await PreparePixel();
        using var disabled = await editor.DeleteAsync($"{shares}/{share.Id}/measurement", Token);
        disabled.EnsureSuccessStatusCode();
        Assert.Equal(image, await ReadPixel(HttpMethod.Get, url + "/pixel", third.Pixel));
        Assert.Equal(new DateTimeOffset?[] { firstPixelAt, null, null }, await observed.ToListAsync(Token));
    }

    [Fact]
    public async Task HostedViewerRecordsOneSessionAfterIndependentConsent()
    {
        var clock = new MeasurementTime(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        var files = new TestSharePdfFiles();
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true")
            .ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(clock);
                services.AddSingleton<ISharePdfFiles>(files);
            }));
        using var editor = Accounts.Client(app);
        using var recipient = Accounts.Client(app);
        var fixture = await PrepareAsync(editor);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var shares = $"{fixture.Workspace}/distributions";
        var expiresAt = clock.Now.AddHours(2);
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, expiresAt,
            Measurement: MeasurementSignals.WebActivity | MeasurementSignals.ViewerActivity);
        var share = await PostAsync<DistributionReference>(editor, shares, request);
        var webOnly = await PostAsync<DistributionReference>(editor, shares,
            request with { RequestId = Guid.NewGuid(), Measurement = MeasurementSignals.WebActivity });
        var second = await PostAsync<DistributionReference>(editor, shares, request with { RequestId = Guid.NewGuid() });
        var web = $"/v1/public/shares/{share.SharePath[3..]}/measurement";
        var url = $"/v1/public/shares/{share.SharePath[3..]}/pdf/measurement";
        var intake = url + "/viewer-request";
        var pageVisible = url + "/page-visible";
        using var pending = await recipient.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.NotFound, pending.StatusCode);
        var pdf = await PostAsync<DistributionPdf>(editor, $"{shares}/{share.Id}/pdf", new { });
        var pdfJob = Assert.Single(files.Attempts);
        await PostAsync<DistributionPdf>(editor, $"{shares}/{webOnly.Id}/pdf", new { });
        await PostAsync<DistributionPdf>(editor, $"{shares}/{second.Id}/pdf", new { });
        using var off = await recipient.GetAsync($"/v1/public/shares/{webOnly.SharePath[3..]}/pdf/measurement", Token);
        Assert.Equal(HttpStatusCode.NotFound, off.StatusCode);

        var webNotice = await GetAsync<WebMeasurementNotice>(recipient, web);
        var webChoice = await PostAsync<WebMeasurementConsent>(recipient, web, new WebMeasurementChoice(webNotice.Challenge, true));
        using var noticeResponse = await recipient.GetAsync(url, Token);
        noticeResponse.EnsureSuccessStatusCode();
        Assert.True(noticeResponse.Headers.CacheControl?.NoStore);
        Assert.False(noticeResponse.Headers.Contains("Set-Cookie"));
        var notice = Assert.IsType<ViewerMeasurementNotice>(await noticeResponse.Content.ReadFromJsonAsync<ViewerMeasurementNotice>(Web, Token));
        await ExpectAsync(recipient, url, new ViewerMeasurementChoice(notice.Challenge, false), HttpStatusCode.NoContent);
        await ExpectAsync(recipient, url, new ViewerMeasurementChoice(webNotice.Challenge, true), HttpStatusCode.NotFound);
        await ExpectAsync(recipient, intake, new ViewerMeasurementSignal(webChoice.Proof), HttpStatusCode.NotFound);

        using var range = new HttpRequestMessage(HttpMethod.Get, pdf.ViewerPath);
        range.Headers.Range = new RangeHeaderValue(0, 4);
        using var partial = await recipient.SendAsync(range, Token);
        Assert.Equal(HttpStatusCode.PartialContent, partial.StatusCode);
        await using var admin = new Operations(host).Independent("postgres");
        var recorded = admin.Database.SqlQuery<Guid>($"""
            SELECT "PdfJob" AS "Value" FROM "PdfViewerRequests" WHERE "Distribution" = {share.Id}
            """);
        Assert.Empty(await recorded.ToListAsync(Token));
        var consent = await PostAsync<ViewerMeasurementConsent>(recipient, url, new ViewerMeasurementChoice(notice.Challenge, true));
        Assert.Equal(clock.Now.AddMinutes(30), consent.ExpiresAt);
        Assert.True(consent.PageVisibilityAllowed);
        var pageOne = new ViewerPageSignal(consent.Proof, 1);
        await ExpectAsync(recipient, pageVisible, pageOne, HttpStatusCode.NotFound);
        Assert.Empty(await recorded.ToListAsync(Token));
        await ExpectAsync(recipient, web + "/page-request", new WebMeasurementSignal(consent.Proof), HttpStatusCode.NotFound);
        await ExpectAsync(recipient, $"/v1/public/shares/{second.SharePath[3..]}/pdf/measurement/viewer-request",
            new ViewerMeasurementSignal(consent.Proof), HttpStatusCode.NotFound);
        await Task.WhenAll(
            ExpectAsync(recipient, intake, new ViewerMeasurementSignal(consent.Proof), HttpStatusCode.NoContent),
            ExpectAsync(recipient, intake, new ViewerMeasurementSignal(consent.Proof), HttpStatusCode.NoContent));
        Assert.Equal(pdfJob, await recorded.SingleAsync(Token));

        await ExpectAsync(recipient, pageVisible, pageOne, HttpStatusCode.NotFound);
        clock.Now = clock.Now.AddSeconds(1);
        await ExpectAsync(recipient, pageVisible, pageOne with { Page = 3 }, HttpStatusCode.NotFound);
        await ExpectAsync(recipient, pageVisible, pageOne with { Proof = webChoice.Proof }, HttpStatusCode.NotFound);
        await ExpectAsync(recipient, $"/v1/public/shares/{second.SharePath[3..]}/pdf/measurement/page-visible",
            pageOne, HttpStatusCode.NotFound);
        await Task.WhenAll(
            ExpectAsync(recipient, pageVisible, pageOne, HttpStatusCode.NoContent),
            ExpectAsync(recipient, pageVisible, pageOne, HttpStatusCode.NoContent));
        await ExpectAsync(recipient, pageVisible, pageOne with { Page = 2 }, HttpStatusCode.NoContent);
        var pages = admin.Database.SqlQuery<int>($"""
            SELECT "Page" AS "Value" FROM "PdfViewerPages" WHERE "Distribution" = {share.Id}
            """);
        Assert.Equal(new[] { 1, 2 }, await pages.OrderBy(page => page).ToListAsync(Token));

        clock.Now = consent.ExpiresAt;
        await ExpectAsync(recipient, pageVisible, pageOne, HttpStatusCode.NotFound);
        await ExpectAsync(recipient, intake, new ViewerMeasurementSignal(consent.Proof), HttpStatusCode.NotFound);
        var nextNotice = await GetAsync<ViewerMeasurementNotice>(recipient, url);
        var next = await PostAsync<ViewerMeasurementConsent>(recipient, url, new ViewerMeasurementChoice(nextNotice.Challenge, true));
        using var disabled = await editor.DeleteAsync($"{shares}/{share.Id}/measurement", Token);
        disabled.EnsureSuccessStatusCode();
        await ExpectAsync(recipient, intake, new ViewerMeasurementSignal(next.Proof), HttpStatusCode.NotFound);
        Assert.Equal(TestSharePdfFiles.Bytes, await recipient.GetByteArrayAsync(pdf.ViewerPath, Token));
        Assert.Equal(pdfJob, await recorded.SingleAsync(Token));

        await using var worker = new Operations(host).Independent("tailorfolio_worker");
        var cleanup = new MeasurementCleanup(worker, clock);
        await cleanup.RemoveExpiredAsync(Token);
        Assert.Equal(pdfJob, await recorded.SingleAsync(Token));
        await admin.Database.ExecuteSqlAsync($"""
            UPDATE "PdfViewerRequests" SET "ObservedAt" = now() - interval '2 hours',
                "DetailUntil" = now() - interval '1 hour' WHERE "Distribution" = {share.Id}
            """, Token);
        await cleanup.RemoveExpiredAsync(Token);
        Assert.Empty(await recorded.ToListAsync(Token));
        Assert.Empty(await pages.ToListAsync(Token));
    }

    [Fact]
    public async Task ExplicitPdfDownloadsDeduplicateAndDeliverDuringMeasurementFailure()
    {
        var clock = new MeasurementTime(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true")
            .ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(clock);
                services.AddSingleton<ISharePdfFiles>(new TestSharePdfFiles());
            }));
        using var editor = Accounts.Client(app);
        using var reader = Accounts.Client(app);
        var fixture = await PrepareAsync(editor);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var shares = $"{fixture.Workspace}/distributions";
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, clock.Now.AddHours(2),
            AllowPdfDownload: true, Measurement: MeasurementSignals.DownloadRequests);
        var share = await PostAsync<DistributionReference>(editor, shares, request);
        var pdf = await PostAsync<DistributionPdf>(editor, $"{shares}/{share.Id}/pdf", new { });
        var path = Assert.IsType<string>(pdf.DownloadPath);
        var url = $"/v1/public/shares/{share.SharePath[3..]}/pdf/measurement";
        var notice = await GetAsync<ViewerMeasurementNotice>(reader, url);
        var consent = await PostAsync<ViewerMeasurementConsent>(reader, url, new ViewerMeasurementChoice(notice.Challenge, true));
        Assert.True(consent.DownloadAllowed);
        Assert.False(consent.ViewerActivityAllowed);
        await ExpectAsync(reader, url + "/viewer-request", new ViewerMeasurementSignal(consent.Proof), HttpStatusCode.NotFound);

        async Task Download(Guid intent, string proof)
        {
            using var body = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["proof"] = proof,
                ["intent"] = intent.ToString()
            });
            using var response = await reader.PostAsync(path, body, Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal(TestSharePdfFiles.Bytes, await response.Content.ReadAsByteArrayAsync(Token));
        }

        await using var admin = new Operations(host).Independent("postgres");
        var observations = admin.Database.SqlQuery<Guid>($"""
            SELECT "Intent" AS "Value" FROM "PdfDownloadRequests" WHERE "Distribution" = {share.Id}
            """);
        Assert.Equal(TestSharePdfFiles.Bytes, await reader.GetByteArrayAsync(path, Token));
        Assert.Equal(TestSharePdfFiles.Bytes, await reader.GetByteArrayAsync(pdf.ViewerPath, Token));
        await Download(Guid.NewGuid(), "invalid");
        Assert.Empty(await observations.ToListAsync(Token));

        var first = Guid.NewGuid();
        await Task.WhenAll(Download(first, consent.Proof), Download(first, consent.Proof));
        Assert.Equal(first, await observations.SingleAsync(Token));
        var second = Guid.NewGuid();
        await admin.Database.ExecuteSqlRawAsync(
            """REVOKE INSERT ON "PdfDownloadRequests" FROM tailorfolio_api""", Token);
        try
        {
            await Download(second, consent.Proof);
            Assert.Equal(first, await observations.SingleAsync(Token));
        }
        finally
        {
            await admin.Database.ExecuteSqlRawAsync(
                """GRANT INSERT ON "PdfDownloadRequests" TO tailorfolio_api""", CancellationToken.None);
        }

        await Download(second, consent.Proof);
        clock.Now = consent.ExpiresAt;
        await Download(Guid.NewGuid(), consent.Proof);
        Assert.Equal(new[] { first, second }.Order(), (await observations.ToListAsync(Token)).Order());
    }

    [Fact]
    public async Task WebLinkMeasurementRequiresCurrentConsentAndApprovedDirectOccurrence()
    {
        var clock = new MeasurementTime(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true")
            .ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(clock);
                services.AddSingleton(new DistributionLinkOrigin("https://share.example.test"));
            }));
        using var editor = Accounts.Client(app);
        using var reader = Accounts.Client(app);
        var fixture = await PrepareAsync(editor, repeatLinks: true);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var shares = $"{fixture.Workspace}/distributions";
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, clock.Now.AddHours(2),
            Measurement: MeasurementSignals.LinkRequests);
        var share = await PostAsync<DistributionReference>(editor, shares, request);
        var links = await GetAsync<DistributionLink[]>(editor, $"{shares}/{share.Id}/links");
        Assert.Equal(2, links.Length);
        var url = $"/v1/public/shares/{share.SharePath[3..]}/measurement";
        var intake = url + "/link-request";

        async Task<WebMeasurementConsent> Accept(string path)
        {
            var notice = await GetAsync<WebMeasurementNotice>(reader, path);
            Assert.Contains("direct web links", notice.Notice);
            return await PostAsync<WebMeasurementConsent>(reader, path, new WebMeasurementChoice(notice.Challenge, true));
        }

        var consent = await Accept(url);
        Assert.True(consent.LinkAllowed);
        Assert.False(consent.WebActivityAllowed);
        await ExpectAsync(reader, url + "/page-request", new WebMeasurementSignal(consent.Proof), HttpStatusCode.NotFound);

        var intent = new WebLinkSignal(consent.Proof, links[0].Slot, Guid.NewGuid());
        await ExpectAsync(reader, intake, intent with { Proof = null }, HttpStatusCode.NotFound);
        await ExpectAsync(reader, intake, intent with { Slot = "unknown-slot" }, HttpStatusCode.NotFound);
        var copy = await PostAsync<DistributionReference>(editor, shares, request with
        {
            RequestId = Guid.NewGuid(),
            Links = [new(links[0].Slot, LinkDelivery.Unmeasured)]
        });
        var copyUrl = $"/v1/public/shares/{copy.SharePath[3..]}/measurement";
        var copyIntake = copyUrl + "/link-request";
        await ExpectAsync(reader, copyIntake, intent, HttpStatusCode.NotFound);
        await ExpectAsync(reader, copyIntake, intent with { Proof = (await Accept(copyUrl)).Proof }, HttpStatusCode.NotFound);
        var redirect = Assert.Single(await GetAsync<DistributionLink[]>(editor, $"{shares}/{copy.Id}/links"),
            link => link.Slot == links[0].Slot);
        using var unmeasured = await reader.GetAsync(redirect.RedirectPath, Token);
        Assert.Equal(HttpStatusCode.Found, unmeasured.StatusCode);
        Assert.Equal(redirect.Destination, unmeasured.Headers.Location?.AbsoluteUri);

        await using var admin = new Operations(host).Independent("postgres");
        var observations = admin.Database.SqlQuery<Guid>($"""
            SELECT "Occurrence" AS "Value" FROM "WebLinkRequests"
            WHERE NOT "Pending" AND "Distribution" IN ({share.Id}, {copy.Id})
            """);
        var pending = admin.Database.SqlQuery<Guid>($"""
            SELECT "Intent" AS "Value" FROM "WebLinkRequests" WHERE "Pending"
            """);
        Assert.Empty(await observations.ToListAsync(Token));
        Assert.Empty(await pending.ToListAsync(Token));

        await using var worker = new Operations(host).Independent("tailorfolio_worker");
        await using var otherWorker = new Operations(host).Independent("tailorfolio_worker");
        var policy = new MeasurementPolicy(3, 30, 90, RetentionAvailable: true);
        var queue = new WebLinkQueue(worker, clock, policy);
        var parallelQueue = new WebLinkQueue(otherWorker, clock, policy);
        await queue.CheckAccessAsync(Token);

        await Task.WhenAll(
            ExpectAsync(reader, intake, intent, HttpStatusCode.NoContent),
            ExpectAsync(reader, intake, intent, HttpStatusCode.NoContent));
        Assert.Equal(intent.Intent, await pending.SingleAsync(Token));
        Assert.Empty(await observations.ToListAsync(Token));
        var batches = await Task.WhenAll(queue.ProcessAsync(Token), parallelQueue.ProcessAsync(Token));
        Assert.Equal(1, batches.Sum(batch => batch.Recorded));
        Assert.Equal(0, batches.Sum(batch => batch.Discarded));
        Assert.Equal(links[0].Occurrence, await observations.SingleAsync(Token));
        await ExpectAsync(reader, intake, intent, HttpStatusCode.NoContent);
        Assert.Empty(await pending.ToListAsync(Token));

        // A policy rollout between admission and processing invalidates the queued observation.
        var second = intent with { Slot = links[1].Slot, Intent = Guid.NewGuid() };
        await ExpectAsync(reader, intake, second, HttpStatusCode.NoContent);
        var updatedPolicy = new WebLinkQueue(worker, clock, policy with { Version = 4 });
        Assert.Equal(new WebLinkBatch(0, 1), await updatedPolicy.ProcessAsync(Token));
        Assert.Empty(await pending.ToListAsync(Token));

        await ExpectAsync(reader, intake, second with { Intent = Guid.NewGuid() }, HttpStatusCode.NoContent);
        using var disabled = await editor.DeleteAsync($"{shares}/{share.Id}/measurement", Token);
        disabled.EnsureSuccessStatusCode();
        await ExpectAsync(reader, intake, intent with { Intent = Guid.NewGuid() }, HttpStatusCode.NotFound);
        Assert.Equal(new WebLinkBatch(0, 1), await queue.ProcessAsync(Token));

        var copyConsent = await Accept(copyUrl);
        await ExpectAsync(reader, copyIntake, second with { Proof = copyConsent.Proof, Intent = Guid.NewGuid() }, HttpStatusCode.NoContent);
        using var withdrawn = await editor.DeleteAsync($"{shares}/{copy.Id}", Token);
        withdrawn.EnsureSuccessStatusCode();
        Assert.Equal(new WebLinkBatch(0, 1), await queue.ProcessAsync(Token));

        var expiring = await PostAsync<DistributionReference>(editor, shares, request with
        {
            RequestId = Guid.NewGuid(),
            ExpiresAt = clock.Now.AddMinutes(10)
        });
        var expiringUrl = $"/v1/public/shares/{expiring.SharePath[3..]}/measurement";
        var expiringConsent = await Accept(expiringUrl);
        await ExpectAsync(reader, expiringUrl + "/link-request",
            intent with { Proof = expiringConsent.Proof, Intent = Guid.NewGuid() }, HttpStatusCode.NoContent);
        clock.Now = expiring.ExpiresAt;
        Assert.Equal(new WebLinkBatch(0, 1), await queue.ProcessAsync(Token));
        Assert.Equal(new WebLinkBatch(0, 0), await parallelQueue.ProcessAsync(Token));
        Assert.Empty(await pending.ToListAsync(Token));
        Assert.Equal(links[0].Occurrence, await observations.SingleAsync(Token));
        Assert.Contains(links[0].Destination, await reader.GetStringAsync(share.SharePath, Token));
    }

    [Fact]
    public async Task ClassificationHistoryTracksRetainedWebActivityAndProcessedLinks()
    {
        var clock = new MeasurementTime(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true")
            .ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var editor = Accounts.Client(app);
        using var reader = Accounts.Client(app);
        var fixture = await PrepareAsync(editor);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, Assert.IsType<string>(review.Approval)));
        var shares = $"{fixture.Workspace}/distributions";
        var share = await PostAsync<DistributionReference>(editor, shares, new CreateDistribution(Guid.NewGuid(), frozen.Id,
            clock.Now.AddHours(2), Measurement: MeasurementSignals.WebActivity | MeasurementSignals.LinkRequests));
        var url = $"/v1/public/shares/{share.SharePath[3..]}/measurement";
        var notice = await GetAsync<WebMeasurementNotice>(reader, url);
        var consent = await PostAsync<WebMeasurementConsent>(reader, url, new WebMeasurementChoice(notice.Challenge, true));
        await ExpectAsync(reader, url + "/page-request", new WebMeasurementSignal(consent.Proof), HttpStatusCode.NoContent);
        var link = Assert.Single(await GetAsync<DistributionLink[]>(editor, $"{shares}/{share.Id}/links"));
        var intent = Guid.NewGuid();
        await ExpectAsync(reader, url + "/link-request", new WebLinkSignal(consent.Proof, link.Slot, intent), HttpStatusCode.NoContent);

        await using var admin = new Operations(host).Independent("postgres");
        await admin.Database.ExecuteSqlAsync($$"""
            INSERT INTO "EngagementDecisions" ("WorkspaceId", "Id", "Distribution", "Navigation", "RuleVersion",
                "Classification", "Reason", "DecidedAt")
            SELECT "WorkspaceId", {{Guid.NewGuid()}}, "Distribution", "Navigation", 'earlier-rules',
                'Unknown', 'NoCorroboratingSignal', "ObservedAt"
            FROM "WebPageRequests" WHERE "Distribution" = {{share.Id}}
            """, Token);
        var versions = admin.Database.SqlQuery<string>($$"""
            SELECT "RuleVersion" AS "Value" FROM "EngagementDecisions"
            WHERE "Distribution" = {{share.Id}} AND "Navigation" IS NOT NULL
            """);
        var classifications = admin.Database.SqlQuery<string>($$"""
            SELECT "Classification" || ':' || "Reason" AS "Value" FROM "EngagementDecisions"
            WHERE "Distribution" = {{share.Id}} AND "RuleVersion" = 'rules-1'
            """);
        var classifiedLinks = admin.Database.SqlQuery<Guid>($$"""
            SELECT "Intent" AS "Value" FROM "EngagementDecisions" WHERE "Distribution" = {{share.Id}} AND "Intent" IS NOT NULL
            """);

        await using var worker = new Operations(host).Independent("tailorfolio_worker");
        await using var otherWorker = new Operations(host).Independent("tailorfolio_worker");
        var policy = new MeasurementPolicy(3, 30, 90, RetentionAvailable: true);
        var first = new EngagementClassificationBatch(worker, clock, policy);
        var second = new EngagementClassificationBatch(otherWorker, clock, policy);
        var today = DateOnly.FromDateTime(clock.Now.UtcDateTime);
        var reportPath = $"{fixture.Workspace}/revisions/{frozen.Id}/engagement?from={today:yyyy-MM-dd}&until={today.AddDays(1):yyyy-MM-dd}";
        var waiting = await GetAsync<EngagementReport>(editor, reportPath);
        Assert.Equal(2, waiting.AwaitingClassification);
        Assert.Equal(0, waiting.LinkTotals.Requests);
        Assert.Equal(EngagementCoverage.Partial, Assert.Single(waiting.Distributions).Coverage);

        await first.CheckAccessAsync(Token);
        await Task.WhenAll(first.ProcessAsync(Token), second.ProcessAsync(Token));
        Assert.Equal(new[] { "earlier-rules", "rules-1" }, (await versions.ToListAsync(Token)).Order());
        Assert.Equal("Unknown:SurfaceUnvalidated", await classifications.SingleAsync(Token));
        Assert.Empty(await classifiedLinks.ToListAsync(Token));

        Assert.Equal(new WebLinkBatch(1, 0), await new WebLinkQueue(worker, clock, policy).ProcessAsync(Token));
        await first.ProcessAsync(Token);
        await second.ProcessAsync(Token);
        Assert.Equal(intent, await classifiedLinks.SingleAsync(Token));
        Assert.Equal(new[] { "Unknown:SurfaceUnvalidated", "Unknown:SurfaceUnvalidated" },
            await classifications.ToListAsync(Token));

        var liveReport = await GetAsync<EngagementReport>(editor, reportPath);
        Assert.Equal(0, liveReport.AwaitingClassification);
        Assert.Equal(1, liveReport.Web.PageRequests);
        Assert.Equal(new LinkCounts(1, 0, 0, 0, 0, 1), liveReport.LinkTotals);
        Assert.True(Assert.Single(liveReport.Distributions).InsufficientEvidence);

        var denied = await Assert.ThrowsAsync<PostgresException>(() => worker.Database.ExecuteSqlRawAsync(
            """UPDATE "EngagementDecisions" SET "Reason" = 'InternalActivity' WHERE false""", Token));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, denied.SqlState);

        await admin.Database.ExecuteSqlAsync($$"""
            UPDATE "WebPageRequests"
            SET "ObservedAt" = now() - interval '2 hours', "DetailUntil" = now() - interval '1 hour'
            WHERE "Distribution" = {{share.Id}}
            """, Token);
        await new MeasurementCleanup(worker, clock).RemoveExpiredAsync(Token);
        Assert.Empty(await versions.ToListAsync(Token));
        Assert.Equal(intent, await classifiedLinks.SingleAsync(Token));
    }

    [Theory]
    [InlineData("human", 1, 1, 1)]
    [InlineData("scanner", 0, 0, 0)]
    [InlineData("preview", 0, 0, 0)]
    [InlineData("ambiguous", 1, 0, 1)]
    public async Task ClassifierEvaluationKeepsUnvalidatedRecipientActivityUnknown(
        string actor, int pageRequests, int visibleNavigations, int linkRequests)
    {
        var clock = new MeasurementTime(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true")
            .ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var editor = Accounts.Client(app);
        using var reader = Accounts.Client(app);
        var fixture = await PrepareAsync(editor);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, Assert.IsType<string>(review.Approval)));
        var shares = $"{fixture.Workspace}/distributions";
        var share = await PostAsync<DistributionReference>(editor, shares, new CreateDistribution(Guid.NewGuid(), frozen.Id,
            clock.Now.AddHours(2), Measurement: MeasurementSignals.WebActivity | MeasurementSignals.LinkRequests));

        // The scripted actor defines the label before any measurement is read.
        using var fetch = new HttpRequestMessage(HttpMethod.Get, share.SharePath);
        if (actor == "preview") fetch.Headers.Add("Purpose", "prefetch");
        using var bundle = await reader.SendAsync(fetch, Token);
        Assert.Equal(HttpStatusCode.OK, bundle.StatusCode);
        if (actor is "human" or "ambiguous")
        {
            var url = $"/v1/public/shares/{share.SharePath[3..]}/measurement";
            var notice = await GetAsync<WebMeasurementNotice>(reader, url);
            var consent = await PostAsync<WebMeasurementConsent>(reader, url, new WebMeasurementChoice(notice.Challenge, true));
            var navigation = new WebMeasurementSignal(consent.Proof);
            await ExpectAsync(reader, url + "/page-request", navigation, HttpStatusCode.NoContent);
            clock.Now = clock.Now.AddSeconds(2);
            if (actor == "human")
                await ExpectAsync(reader, url + "/page-visible", navigation, HttpStatusCode.NoContent);
            var link = Assert.Single(await GetAsync<DistributionLink[]>(editor, $"{shares}/{share.Id}/links"));
            await ExpectAsync(reader, url + "/link-request", new WebLinkSignal(consent.Proof, link.Slot, Guid.NewGuid()),
                HttpStatusCode.NoContent);
        }

        await using var worker = new Operations(host).Independent("tailorfolio_worker");
        var policy = new MeasurementPolicy(3, 30, 90, RetentionAvailable: true);
        await new WebLinkQueue(worker, clock, policy).ProcessAsync(Token);
        await new EngagementClassificationBatch(worker, clock, policy).ProcessAsync(Token);

        var date = DateOnly.FromDateTime(clock.Now.UtcDateTime);
        var report = await GetAsync<EngagementReport>(editor,
            $"{fixture.Workspace}/revisions/{frozen.Id}/engagement?from={date:yyyy-MM-dd}&until={date.AddDays(1):yyyy-MM-dd}");
        Assert.Equal(0, report.AwaitingClassification);
        Assert.Equal(new WebActivityCounts(pageRequests, 0, visibleNavigations, 0, 0, 0), report.Web);
        Assert.Equal(new LinkCounts(linkRequests, 0, 0, 0, 0, linkRequests), report.LinkTotals);

        await using var admin = new Operations(host).Independent("postgres");
        var decisions = await admin.Database.SqlQuery<string>($$"""
            SELECT "Classification" || ':' || "Reason" AS "Value" FROM "EngagementDecisions"
            WHERE "Distribution" = {{share.Id}}
            """).ToListAsync(Token);
        Assert.Equal(pageRequests + linkRequests, decisions.Count);
        Assert.All(decisions, decision => Assert.Equal("Unknown:SurfaceUnvalidated", decision));
    }

    [Fact]
    public async Task OwnerEngagementReportUsesLocalWindowsAndKeepsEventSeriesIndependent()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        const string zone = "America/Los_Angeles";
        var window = Assert.IsType<EngagementWindow>(EngagementWindow.Resolve(today, today.AddDays(1), zone));
        var wallTime = DateTimeOffset.UtcNow;
        var clock = new MeasurementTime(wallTime);
        await using var app = host.WithWebHostBuilder(builder => builder
            .UseSetting("Measurement:PolicyVersion", "3")
            .UseSetting("Measurement:DetailDays", "30")
            .UseSetting("Measurement:AggregateDays", "90")
            .UseSetting("Measurement:RetentionAvailable", "true")
            .ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var editor = Accounts.Client(app);
        using var otherOwner = Accounts.Client(app);
        await accounts.Register(otherOwner);
        var fixture = await PrepareAsync(editor, repeatLinks: true);
        var review = await PostAsync<RevisionReview>(editor, $"{fixture.Revisions}/review", new ReviewRevision());
        var frozen = await PostAsync<RevisionSummary>(editor, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, Assert.IsType<string>(review.Approval)));
        var shares = $"{fixture.Workspace}/distributions";
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, wallTime.AddHours(2),
            AllowPdfDownload: true, Measurement: MeasurementSignals.All & ~MeasurementSignals.PdfLinkRequests);
        var firstCopy = await PostAsync<DistributionReference>(editor, shares, request);
        var secondCopy = await PostAsync<DistributionReference>(editor, shares, request with { RequestId = Guid.NewGuid() });
        var off = await PostAsync<DistributionReference>(editor, shares,
            request with { RequestId = Guid.NewGuid(), Measurement = MeasurementSignals.None });
        var links = await GetAsync<DistributionLink[]>(editor, $"{shares}/{firstCopy.Id}/links");
        Assert.Equal(2, links.Length);
        var secondLink = (await GetAsync<DistributionLink[]>(editor, $"{shares}/{secondCopy.Id}/links"))[0];
        await using var admin = new Operations(host).Independent("postgres");
        var workspace = await admin.Database.SqlQuery<Guid>($"""
            SELECT "WorkspaceId" AS "Value" FROM "ResumeDistributions" WHERE "Id" = {firstCopy.Id}
            """).SingleAsync(Token);
        await admin.Database.ExecuteSqlAsync($$"""
            UPDATE "ResumeDistributions" SET "MeasurementStartedAt" = {{window.Start.AddHours(-1)}}
            WHERE "Id" IN ({{firstCopy.Id}}, {{secondCopy.Id}});
            """, Token);
        var observed = window.Start;
        var detail = wallTime.AddHours(1);
        var revision = frozen.Id;
        var originalFirst = Guid.NewGuid();

        async Task RecordLink(Guid copy, Guid occurrence, Guid intent, int minute, string classification)
        {
            var at = observed.AddMinutes(minute);
            await admin.Database.ExecuteSqlAsync($$"""
                INSERT INTO "WebLinkRequests" ("WorkspaceId", "Distribution", "Occurrence", "Intent", "Revision", "Navigation",
                    "PolicyVersion", "CollectionVersion", "ObservedAt", "DetailUntil", "AggregateUntil", "Pending")
                VALUES ({{workspace}}, {{copy}}, {{occurrence}}, {{intent}}, {{revision}}, {{Guid.NewGuid()}}, 3, 1,
                    {{at}}, {{detail}}, {{detail}}, false) ON CONFLICT DO NOTHING;
                INSERT INTO "EngagementDecisions" ("WorkspaceId", "Id", "Distribution", "Occurrence", "Intent", "RuleVersion",
                    "Classification", "Reason", "DecidedAt", "Automation")
                VALUES ({{workspace}}, {{Guid.NewGuid()}}, {{copy}}, {{occurrence}}, {{intent}}, 'rules-1', {{classification}},
                    'NoCorroboratingSignal', {{wallTime}}, CASE WHEN {{classification}} = 'SuspectedAutomation' THEN 'SecurityScanner' END)
                    ON CONFLICT DO NOTHING;
                """, Token);
        }

        // Use the supplied fixture labels as decisions without approving unvalidated production surfaces.
        var first = links[0].Occurrence;
        await RecordLink(firstCopy.Id, first, Guid.NewGuid(), -3, "SuspectedAutomation");
        await RecordLink(firstCopy.Id, first, Guid.NewGuid(), -2, "Unknown");
        await RecordLink(firstCopy.Id, first, originalFirst, -1, "LikelyHuman");
        await RecordLink(firstCopy.Id, first, Guid.NewGuid(), 0, "LikelyHuman");
        await RecordLink(firstCopy.Id, first, Guid.NewGuid(), 1, "SuspectedAutomation");
        var repeat = Guid.NewGuid();
        await RecordLink(firstCopy.Id, first, repeat, 2, "LikelyHuman");
        await RecordLink(firstCopy.Id, first, repeat, 2, "LikelyHuman");
        await RecordLink(firstCopy.Id, links[1].Occurrence, Guid.NewGuid(), 3, "LikelyHuman");
        await RecordLink(secondCopy.Id, secondLink.Occurrence, Guid.NewGuid(), 4, "LikelyHuman");

        var webSession = Guid.NewGuid();
        var observedLater = observed.AddMinutes(5);
        foreach (var (session, at, pixel) in new (Guid, DateTimeOffset, DateTimeOffset?)[]
            { (webSession, observed, observed.AddSeconds(1)), (webSession, observedLater, null), (Guid.NewGuid(), observedLater, null) })
        {
            var navigation = Guid.NewGuid();
            await admin.Database.ExecuteSqlAsync($$"""
                INSERT INTO "WebPageRequests" ("WorkspaceId", "Distribution", "Navigation", "Revision", "PolicyVersion",
                    "CollectionVersion", "ObservedAt", "DetailUntil", "AggregateUntil", "VisibleAt", "Session", "PixelAt")
                VALUES ({{workspace}}, {{firstCopy.Id}}, {{navigation}}, {{revision}}, 3, 1,
                    {{at}}, {{detail}}, {{detail}}, {{at.AddSeconds(2)}}, {{session}}, {{pixel}});
                INSERT INTO "EngagementDecisions" ("WorkspaceId", "Id", "Distribution", "Navigation", "RuleVersion",
                    "Classification", "Reason", "DecidedAt")
                VALUES ({{workspace}}, {{Guid.NewGuid()}}, {{firstCopy.Id}}, {{navigation}}, 'rules-1', 'LikelyHuman',
                    'ForegroundActivation', {{wallTime}});
                """, Token);
        }
        var viewer = Guid.NewGuid();
        var job = Guid.NewGuid();
        var download = Guid.NewGuid();
        await admin.Database.ExecuteSqlAsync($$"""
            INSERT INTO "PdfViewerRequests" ("WorkspaceId", "Distribution", "Session", "Revision", "PdfJob", "PolicyVersion",
                "CollectionVersion", "ObservedAt", "DetailUntil", "AggregateUntil")
            VALUES ({{workspace}}, {{firstCopy.Id}}, {{viewer}}, {{revision}}, {{job}}, 3, 1, {{observed}}, {{detail}}, {{detail}});
            INSERT INTO "PdfViewerPages" ("WorkspaceId", "Distribution", "Session", "Page", "ObservedAt")
            VALUES ({{workspace}}, {{firstCopy.Id}}, {{viewer}}, 1, {{observed.AddSeconds(2)}}),
                   ({{workspace}}, {{firstCopy.Id}}, {{viewer}}, 2, {{observed.AddSeconds(3)}}),
                   ({{workspace}}, {{firstCopy.Id}}, {{viewer}}, 1, {{observed.AddSeconds(4)}})
            ON CONFLICT DO NOTHING;
            INSERT INTO "PdfDownloadRequests" ("WorkspaceId", "Distribution", "Intent", "Revision", "PdfJob", "PolicyVersion",
                "CollectionVersion", "ObservedAt", "DetailUntil", "AggregateUntil")
            VALUES ({{workspace}}, {{firstCopy.Id}}, {{download}}, {{revision}}, {{job}}, 3, 1, {{observed}}, {{detail}}, {{detail}}),
                   ({{workspace}}, {{firstCopy.Id}}, {{download}}, {{revision}}, {{job}}, 3, 1, {{observed}}, {{detail}}, {{detail}})
            ON CONFLICT DO NOTHING;
            """, Token);

        var route = $"{fixture.Workspace}/revisions/{revision}/engagement";
        var dates = $"?from={today:yyyy-MM-dd}&until={today.AddDays(1):yyyy-MM-dd}";
        var path = route + dates + "&timeZone=America%2FLos_Angeles";
        var report = await GetAsync<EngagementReport>(editor, path);
        Assert.Equal(window, report.Filters.Window);
        Assert.Equal(new LinkCounts(5, 2, 2, 0, 1, 0), report.LinkTotals);
        Assert.Equal(new WebActivityCounts(3, 1, 3, 1, 1, 0), report.Web);
        Assert.Equal(new HostedPdfActivityCounts(1, 2, 1), report.HostedPdf);
        Assert.Equal(EngagementCoverage.TrackingOff, Assert.Single(report.Distributions, item => item.Distribution == off.Id).Coverage);
        Assert.All(report.Links, link => Assert.Equal("example.test", link.Host));

        var occurrencePath = path + $"&distribution={firstCopy.Id}&occurrence={first}";
        var single = await GetAsync<EngagementReport>(editor, occurrencePath);
        Assert.Equal(new LinkCounts(3, 0, 2, 0, 1, 0), single.LinkTotals);
        Assert.Equal(first, Assert.Single(single.Links).Occurrence);
        var filtered = await GetAsync<EngagementReport>(editor, occurrencePath + "&linkClassification=LikelyHuman");
        Assert.Equal(new LinkCounts(2, 0, 2, 0, 0, 0), filtered.LinkTotals);
        var utc = await GetAsync<EngagementReport>(editor, route + dates + $"&distribution={firstCopy.Id}&occurrence={first}");
        Assert.Equal(new LinkCounts(6, 1, 2, 0, 2, 1), utc.LinkTotals);

        await admin.Database.ExecuteSqlAsync($$"""
            UPDATE "EngagementDecisions" SET "RuleVersion" = 'fixture-prior' WHERE "Intent" = {{originalFirst}};
            """, Token);
        await RecordLink(firstCopy.Id, first, originalFirst, -1, "SuspectedAutomation");
        var revised = await GetAsync<EngagementReport>(editor, occurrencePath);
        Assert.Equal(new LinkCounts(3, 1, 1, 0, 1, 0), revised.LinkTotals);

        using var denied = await otherOwner.GetAsync(path, Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var invalid = await editor.GetAsync(route + dates + "&timeZone=missing-zone", Token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
    }

    private sealed class MeasurementTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task SharesKeepTheirApprovedRevisionAndCanBeRevokedOrExpiredIndependently()
    {
        using var client = Accounts.Client(host);
        var fixture = await PrepareAsync(client);
        var review = await PostAsync<RevisionReview>(client, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(client, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var approved = await client.GetStringAsync($"{fixture.Revisions}/{frozen.Id}/recipient", Token);
        var endpoint = $"{fixture.Workspace}/distributions";
        var expires = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, expires);

        await ExpectAsync(client, endpoint, request with { ExpiresAt = expires.AddHours(-2) }, HttpStatusCode.UnprocessableEntity);
        var share = await PostAsync<DistributionReference>(client, endpoint, request);
        Assert.Equal(share, await PostAsync<DistributionReference>(client, endpoint, request));
        await ExpectAsync(client, endpoint, request with { ExpiresAt = expires.AddHours(1) }, HttpStatusCode.Conflict);
        var other = await PostAsync<DistributionReference>(client, endpoint, request with
        {
            RequestId = Guid.NewGuid(),
            Measurement = MeasurementSignals.WebActivity
        });
        var measurement = await client.GetFromJsonAsync<MeasurementState>($"{endpoint}/{other.Id}/measurement", Web, Token);
        Assert.Equal(new(MeasurementSignals.WebActivity, null, 1, MeasurementStatus.PolicyUnavailable, null), measurement);
        Assert.NotEqual(share.SharePath, other.SharePath);
        Assert.Matches("^/r/[a-f0-9]{64}$", share.SharePath);

        using var recipient = Accounts.Client(host);
        using var opened = await recipient.GetAsync(share.SharePath, Token);
        Assert.True(opened.Headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", Assert.Single(opened.Headers.GetValues("Referrer-Policy")));
        var delivered = await opened.Content.ReadAsStringAsync(Token);
        Assert.Contains(OldFact, delivered);
        Assert.DoesNotContain(HiddenText, delivered);
        Assert.DoesNotContain(fixture.Owner.Workspace.ToString(), delivered);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(approved), JsonNode.Parse(delivered)));

        using var outsider = Accounts.Client(host);
        var stranger = await accounts.Register(outsider);
        await ExpectAsync(outsider, $"/v1/workspaces/{stranger.Workspace}/distributions", request, HttpStatusCode.NotFound);
        using var denied = await outsider.DeleteAsync($"{endpoint}/{share.Id}", Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);

        using var withdrawn = await client.DeleteAsync($"{endpoint}/{share.Id}", Token);
        withdrawn.EnsureSuccessStatusCode();
        var revoked = Assert.IsType<DistributionReference>(await withdrawn.Content.ReadFromJsonAsync<DistributionReference>(Web, Token));
        Assert.NotNull(revoked.RevokedAt);
        Assert.Equal(revoked, await PostAsync<DistributionReference>(client, endpoint, request));
        using var unavailable = await recipient.GetAsync(share.SharePath, Token);
        Assert.Equal(HttpStatusCode.NotFound, unavailable.StatusCode);
        Assert.Equal(delivered, await recipient.GetStringAsync(other.SharePath, Token));

        using var later = host.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(new FixedTime(expires))));
        using var expiredRecipient = Accounts.Client(later);
        using var expired = await expiredRecipient.GetAsync(other.SharePath, Token);
        Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);
        Assert.Equal(approved, await client.GetStringAsync($"{fixture.Revisions}/{frozen.Id}/recipient", Token));

        await using var unscoped = accounts.Independent();
        Assert.Equal(0, await unscoped.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM "ResumeDistributions" WHERE "Id" = {other.Id}
            """).SingleAsync(Token));
    }

    [Fact]
    public async Task ActivatesOnlySuccessfulPdfStagesAndAuthorizesEachDeliveryPath()
    {
        var files = new TestSharePdfFiles();
        using var app = host.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ISharePdfFiles>(files)));
        using var owner = Accounts.Client(app);
        using var recipient = Accounts.Client(app);
        var fixture = await PrepareAsync(owner);
        var review = await PostAsync<RevisionReview>(owner, $"{fixture.Revisions}/review", new ReviewRevision(Paper: PaperSize.A4));
        Assert.NotNull(review.Approval);
        var freeze = new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval);
        await ExpectAsync(owner, fixture.Revisions, freeze with { Paper = PaperSize.Letter }, HttpStatusCode.PreconditionFailed);
        var frozen = await PostAsync<RevisionSummary>(owner, fixture.Revisions, freeze with { Paper = PaperSize.A4 });
        Assert.Equal(new StylePaper(PaperSize.A4), review.Recipient?.Document.Page[StyleToken.Paper]);
        var restored = await PostAsync<DraftReference>(owner, $"{fixture.Revisions}/{frozen.Id}/restore",
            new RestoreRevision(Guid.NewGuid(), "Restored review paper"));
        var restoredDesign = await GetAsync<DraftDesignSnapshot>(owner, $"{fixture.Workspace}/resumes/{restored.Id}/design");
        Assert.Equal(new StylePaper(PaperSize.A4), restoredDesign.Design.PageOverrides?[StyleToken.Paper]);
        var endpoint = $"{fixture.Workspace}/distributions";
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, DateTimeOffset.UtcNow.AddHours(1));
        var share = await PostAsync<DistributionReference>(owner, endpoint, request);
        var viewer = "/viewer/" + share.SharePath.Split('/')[^1];
        var access = "/v1/public/shares/" + share.SharePath.Split('/')[^1] + "/pdf";
        var export = $"{endpoint}/{share.Id}/pdf";

        files.StageSucceeds = false;
        await ExpectAsync(owner, export, new { }, HttpStatusCode.ServiceUnavailable);
        using var unavailable = await recipient.GetAsync(viewer + "/file", Token);
        Assert.Equal(HttpStatusCode.NotFound, unavailable.StatusCode);
        using var unpublishedAccess = await recipient.GetAsync(access, Token);
        Assert.Equal(HttpStatusCode.NotFound, unpublishedAccess.StatusCode);

        files.StageSucceeds = true;
        var pdf = await PostAsync<DistributionPdf>(owner, export, new { });
        Assert.Equal(viewer + "/file", pdf.ViewerPath);
        Assert.Null(pdf.DownloadPath);
        using var viewerAccess = await recipient.GetAsync(access, Token);
        viewerAccess.EnsureSuccessStatusCode();
        Assert.True(viewerAccess.Headers.CacheControl?.NoStore);
        Assert.False(Assert.IsType<RecipientPdfAccess>(await viewerAccess.Content.ReadFromJsonAsync<RecipientPdfAccess>(Web, Token)).AllowDownload);
        Assert.Equal(await recipient.GetStringAsync(share.SharePath, Token),
            await recipient.GetStringAsync("/v1/public/shares/" + share.SharePath.Split('/')[^1], Token));
        Assert.Equal(pdf, await PostAsync<DistributionPdf>(owner, export, new { }));
        Assert.Equal(2, files.Attempts.Count);
        Assert.Single(files.Attempts.Distinct());
        Assert.Contains(OldFact, files.LastBundle);
        Assert.DoesNotContain(HiddenText, files.LastBundle);

        using var range = new HttpRequestMessage(HttpMethod.Get, pdf.ViewerPath);
        range.Headers.Range = new RangeHeaderValue(0, 4);
        using var partial = await recipient.SendAsync(range, Token);
        Assert.Equal(HttpStatusCode.PartialContent, partial.StatusCode);
        Assert.Equal("%PDF-", await partial.Content.ReadAsStringAsync(Token));
        Assert.True(partial.Headers.CacheControl?.NoStore);
        Assert.Null(partial.Content.Headers.ContentDisposition);
        using var blockedDownload = await recipient.GetAsync(viewer + "/download", Token);
        Assert.Equal(HttpStatusCode.NotFound, blockedDownload.StatusCode);
        using var ownerDownload = await owner.GetAsync(export, Token);
        ownerDownload.EnsureSuccessStatusCode();
        Assert.Equal("attachment", ownerDownload.Content.Headers.ContentDisposition?.DispositionType);

        var downloadable = await PostAsync<DistributionReference>(owner, endpoint,
            request with { RequestId = Guid.NewGuid(), AllowPdfDownload = true });
        var nextExport = $"{endpoint}/{downloadable.Id}/pdf";
        var second = await PostAsync<DistributionPdf>(owner, nextExport, new { });
        var secondAccess = "/v1/public/shares/" + downloadable.SharePath.Split('/')[^1] + "/pdf";
        Assert.True((await GetAsync<RecipientPdfAccess>(recipient, secondAccess)).AllowDownload);
        using var download = await recipient.GetAsync(Assert.IsType<string>(second.DownloadPath), Token);
        download.EnsureSuccessStatusCode();
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(TestSharePdfFiles.Bytes, await download.Content.ReadAsByteArrayAsync(Token));

        using var withdrawn = await owner.DeleteAsync($"{endpoint}/{share.Id}", Token);
        withdrawn.EnsureSuccessStatusCode();
        using var afterWithdrawal = await recipient.SendAsync(new HttpRequestMessage(HttpMethod.Get, pdf.ViewerPath)
        {
            Headers = { Range = new RangeHeaderValue(0, 4) }
        }, Token);
        Assert.Equal(HttpStatusCode.NotFound, afterWithdrawal.StatusCode);
        using var withdrawnAccess = await recipient.GetAsync(access, Token);
        Assert.Equal(HttpStatusCode.NotFound, withdrawnAccess.StatusCode);
        Assert.Equal(TestSharePdfFiles.Bytes, await recipient.GetByteArrayAsync(second.ViewerPath, Token));

        using var expiredApp = app.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<TimeProvider>(new FixedTime(request.ExpiresAt))));
        using var expiredRecipient = Accounts.Client(expiredApp);
        using var expired = await expiredRecipient.GetAsync(second.ViewerPath, Token);
        Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);

        var pending = await PostAsync<DistributionReference>(owner, endpoint, request with { RequestId = Guid.NewGuid() });
        files.Pause = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var render = owner.PostAsJsonAsync($"{endpoint}/{pending.Id}/pdf", new { }, Web, Token);
        try
        {
            await files.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
            using var revokeDuringRender = await owner.DeleteAsync($"{endpoint}/{pending.Id}", Token);
            revokeDuringRender.EnsureSuccessStatusCode();
        }
        finally
        {
            files.Pause.TrySetResult();
        }
        using var deniedActivation = await render;
        Assert.Equal(HttpStatusCode.NotFound, deniedActivation.StatusCode);

        var canceledShare = await PostAsync<DistributionReference>(owner, endpoint, request with { RequestId = Guid.NewGuid() });
        files.Pause = new(TaskCreationOptions.RunContinuationsAsynchronously);
        files.Paused = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var scope = app.Services.CreateAsyncScope();
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var canceled = scope.ServiceProvider.GetRequiredService<IDistributions>()
            .RenderPdfAsync(fixture.Owner, canceledShare.Id, cancelled.Token);
        await files.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceled);
        var canceledViewer = "/viewer/" + canceledShare.SharePath.Split('/')[^1] + "/file";
        using var canceledAccess = await recipient.GetAsync(canceledViewer, Token);
        Assert.Equal(HttpStatusCode.NotFound, canceledAccess.StatusCode);

        files.Pause = null;
        var privateShare = await PostAsync<DistributionReference>(owner, endpoint,
            request with { RequestId = Guid.NewGuid(), PrivateExport = true });
        Assert.Empty(privateShare.SharePath);
        var privatePath = $"{endpoint}/{privateShare.Id}/pdf";
        var privatePdf = await PostAsync<DistributionPdf>(owner, privatePath, new { });
        Assert.Empty(privatePdf.ViewerPath);
        Assert.Equal(TestSharePdfFiles.Bytes, await owner.GetByteArrayAsync(privatePath, Token));
        var shares = await GetAsync<DistributionReference[]>(owner, $"{endpoint}?revision={frozen.Id}");
        Assert.True(Assert.Single(shares, item => item.Id == privateShare.Id).PdfReady);

        string secret;
        await using (var db = accounts.Independent())
        {
            await using var tx = await db.Database.BeginTransactionAsync(Token);
            await db.SetOwnerAsync(fixture.Owner.Actor, Token);
            secret = await db.Database.SqlQuery<string>($"""
                SELECT "Reference" AS "Value" FROM "ResumeDistributions" WHERE "Id" = {privateShare.Id}
                """).SingleAsync(Token);
        }
        using var privateViewer = await recipient.GetAsync($"/viewer/{secret}/file", Token);
        using var privateWeb = await recipient.GetAsync($"/r/{secret}", Token);
        using var privateAccess = await recipient.GetAsync($"/v1/public/shares/{secret}/pdf", Token);
        Assert.Equal(HttpStatusCode.NotFound, privateAccess.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, privateViewer.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, privateWeb.StatusCode);
    }

    [Fact]
    public async Task PdfLinksKeepApprovedTargetsAndMeasureOnlyTheSelectedArtifact()
    {
        var files = new TestSharePdfFiles();
        var policy = new MeasurementPolicy(3, 30, 90, true, AutomaticPolicyVersion: 3);
        using var app = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddSingleton<ISharePdfFiles>(files);
            services.AddSingleton(policy);
            services.AddSingleton(new DistributionLinkOrigin("https://share.example.test"));
        }));
        using var owner = Accounts.Client(app);
        using var reader = Accounts.Client(app);
        var fixture = await PrepareAsync(owner, repeatLinks: true);
        var review = await PostAsync<RevisionReview>(owner, $"{fixture.Revisions}/review", new ReviewRevision());
        var frozen = await PostAsync<RevisionSummary>(owner, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, Assert.IsType<string>(review.Approval)));
        var endpoint = $"{fixture.Workspace}/distributions";
        var slots = review.Recipient!.Document.Destinations;
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, DateTimeOffset.UtcNow.AddHours(1),
            Links: [new(slots[1].Handle, LinkDelivery.Unmeasured)], Measurement: MeasurementSignals.PdfLinkRequests);
        var share = await PostAsync<DistributionReference>(owner, endpoint, request);
        await PostAsync<DistributionPdf>(owner, $"{endpoint}/{share.Id}/pdf", new { });
        var links = Assert.IsType<JsonArray>(JsonNode.Parse(files.LastBundle!)?["document"]?["destinations"]);
        var tracked = new Uri(links[0]!["destination"]!.GetValue<string>()).AbsolutePath;
        Assert.StartsWith("/l/pdf/", tracked);
        Assert.DoesNotContain(share.SharePath[3..], tracked);
        Assert.DoesNotContain("/l/pdf/", links[1]!["destination"]!.GetValue<string>());
        Assert.DoesNotContain("/l/pdf/", await reader.GetStringAsync(share.SharePath, Token));
        using var fake = await reader.GetAsync(tracked + "x", Token);
        Assert.Equal(HttpStatusCode.NotFound, fake.StatusCode);
        using var optedOut = new HttpRequestMessage(HttpMethod.Get, tracked);
        optedOut.Headers.Add("Sec-GPC", "1");
        using var skipped = await reader.SendAsync(optedOut, Token);
        Assert.Equal(HttpStatusCode.Found, skipped.StatusCode);
        using var redirect = await reader.GetAsync(tracked + "?destination=https://other.example.test/", Token);
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.Equal(slots[0].Destination, redirect.Headers.Location?.AbsoluteUri);
        await using var worker = new Operations(host).Independent("tailorfolio_worker");
        var queue = new WebLinkQueue(worker, TimeProvider.System, policy);
        Assert.Equal(new WebLinkBatch(1, 0), await queue.ProcessAsync(Token));
        using var off = await owner.DeleteAsync($"{endpoint}/{share.Id}/measurement", Token);
        off.EnsureSuccessStatusCode();
        using var unmeasured = await reader.GetAsync(tracked, Token);
        Assert.Equal(HttpStatusCode.Found, unmeasured.StatusCode);
        Assert.Equal(new WebLinkBatch(0, 0), await queue.ProcessAsync(Token));
        using var withdrawn = await owner.DeleteAsync($"{endpoint}/{share.Id}", Token);
        withdrawn.EnsureSuccessStatusCode();
        using var expired = await reader.GetAsync(tracked, Token);
        Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);
    }

    [Fact]
    public async Task PlansDistinctFrozenSlotsAndStopsOnlyTheRequestedRedirects()
    {
        var files = new TestSharePdfFiles();
        using var app = host.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<ISharePdfFiles>(files);
                services.AddSingleton(new DistributionLinkOrigin("https://share.example.test"));
            }));
        using var owner = Accounts.Client(app);
        using var recipient = Accounts.Client(app);
        using var otherOwner = Accounts.Client(app);
        await accounts.Register(otherOwner);
        var fixture = await PrepareAsync(owner, repeatLinks: true);
        var review = await PostAsync<RevisionReview>(owner, $"{fixture.Revisions}/review", new ReviewRevision());
        Assert.NotNull(review.Approval);
        var frozen = await PostAsync<RevisionSummary>(owner, fixture.Revisions,
            new FreezeRevision(Guid.NewGuid(), review.Reference.DraftVersion, review.Reference.Version, review.Approval));
        var slots = review.Recipient!.Document.Destinations;
        Assert.Equal(2, slots.Length);
        Assert.Equal(slots[0].Destination, slots[1].Destination);
        Assert.NotEqual(slots[0].Handle, slots[1].Handle);

        var endpoint = $"{fixture.Workspace}/distributions";
        var request = new CreateDistribution(Guid.NewGuid(), frozen.Id, DateTimeOffset.UtcNow.AddHours(1),
            Links: slots.Select(slot => new DistributionLinkChoice(slot.Handle, LinkDelivery.Unmeasured)).ToArray());
        var share = await PostAsync<DistributionReference>(owner, endpoint, request);
        var planPath = $"{endpoint}/{share.Id}/links";
        Assert.Equal(share, await PostAsync<DistributionReference>(owner, endpoint,
            request with { Links = request.Links!.Reverse().ToArray() }));
        await ExpectAsync(owner, endpoint, request with { Links = null }, HttpStatusCode.Conflict);
        await ExpectAsync(owner, endpoint, request with { RequestId = Guid.NewGuid(), PrivateExport = true }, HttpStatusCode.UnprocessableEntity);
        await ExpectAsync(owner, endpoint, request with
        {
            RequestId = Guid.NewGuid(),
            Links = [new("unknown-slot", LinkDelivery.Unmeasured)]
        }, HttpStatusCode.UnprocessableEntity);

        var links = await GetAsync<DistributionLink[]>(owner, planPath);
        Assert.Equal(2, links.Length);
        Assert.Equal(2, links.Select(link => link.Occurrence).Distinct().Count());
        Assert.Equal(2, links.Select(link => link.RedirectPath).Distinct().Count());
        Assert.All(links, link => Assert.False(link.Disabled));
        using var foreign = await otherOwner.GetAsync(planPath, Token);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using var outsider = await recipient.GetAsync(planPath, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, outsider.StatusCode);
        using var foreignDisable = await otherOwner.DeleteAsync(planPath + "/" + links[0].Occurrence, Token);
        Assert.Equal(HttpStatusCode.NotFound, foreignDisable.StatusCode);

        var paths = links.Select(link => Assert.IsType<string>(link.RedirectPath)).ToArray();
        Assert.All(paths, path => Assert.Matches("^/l/[a-f0-9]{64}$", path));
        var bundle = await recipient.GetFromJsonAsync<JsonObject>(share.SharePath, Token);
        var destinations = Assert.IsType<JsonArray>(bundle?["document"]?["destinations"]);
        Assert.All(paths, path => Assert.Contains(destinations, entry =>
            entry?["destination"]?.GetValue<string>() == "https://share.example.test" + path));
        await PostAsync<DistributionPdf>(owner, $"{endpoint}/{share.Id}/pdf", new { });
        Assert.All(paths, path => Assert.Contains("https://share.example.test" + path, files.LastBundle));
        Assert.Equal(links, await GetAsync<DistributionLink[]>(owner, planPath));

        using var redirect = await recipient.GetAsync(paths[0] + "?destination=https://other.example.test/", Token);
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.Equal(slots[0].Destination, redirect.Headers.Location?.AbsoluteUri);
        Assert.True(redirect.Headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", Assert.Single(redirect.Headers.GetValues("Referrer-Policy")));
        var copy = await PostAsync<DistributionReference>(owner, endpoint, request with { RequestId = Guid.NewGuid() });
        var copyLinks = await GetAsync<DistributionLink[]>(owner, $"{endpoint}/{copy.Id}/links");
        Assert.DoesNotContain(copyLinks, link => links.Any(original =>
            original.Occurrence == link.Occurrence || original.RedirectPath == link.RedirectPath));

        var filtered = await PostAsync<DistributionReference>(owner, endpoint, request with
        {
            RequestId = Guid.NewGuid(),
            Links = [new(slots[0].Handle, LinkDelivery.Disabled)]
        });
        var filteredBundle = await recipient.GetFromJsonAsync<JsonObject>(filtered.SharePath, Token);
        var remaining = Assert.Single(Assert.IsType<JsonArray>(filteredBundle?["document"]?["destinations"]));
        Assert.Equal(slots[1].Handle, remaining?["handle"]?.GetValue<string>());
        Assert.Equal(slots[1].Destination, remaining?["destination"]?.GetValue<string>());

        using var disabled = await owner.DeleteAsync(planPath + "/" + links[0].Occurrence, Token);
        Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        Assert.Equal(share with { PdfReady = true }, await PostAsync<DistributionReference>(owner, endpoint, request));
        using var denied = await recipient.GetAsync(paths[0], Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.Null(denied.Headers.Location);
        using var sibling = await recipient.GetAsync(paths[1], Token);
        Assert.Equal(HttpStatusCode.Found, sibling.StatusCode);
        using var withdrawn = await owner.DeleteAsync($"{endpoint}/{share.Id}", Token);
        withdrawn.EnsureSuccessStatusCode();
        using var afterWithdrawal = await recipient.GetAsync(paths[1], Token);
        Assert.Equal(HttpStatusCode.NotFound, afterWithdrawal.StatusCode);
        using var activeCopy = await recipient.GetAsync(copyLinks[0].RedirectPath, Token);
        Assert.Equal(HttpStatusCode.Found, activeCopy.StatusCode);

        using var expiredApp = app.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<TimeProvider>(new FixedTime(request.ExpiresAt))));
        using var expiredRecipient = Accounts.Client(expiredApp);
        using var expired = await expiredRecipient.GetAsync(copyLinks[0].RedirectPath, Token);
        Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);

        await using var db = accounts.Independent();
        await using (var scoped = await db.Database.BeginTransactionAsync(Token))
        {
            var reference = copyLinks[0].RedirectPath!.Split('/')[^1];
            await db.Database.ExecuteSqlAsync($"SELECT set_config('app.link_ref', {reference}, true)", Token);
            Assert.Equal(1, await db.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM "DistributionLinks"
                """).SingleAsync(Token));
            Assert.Equal(0, await db.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM "ResumeDistributions"
                """).SingleAsync(Token));
        }
        Assert.Equal(0, await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM "DistributionLinks"
            """).SingleAsync(Token));
    }

    private sealed class TestSharePdfFiles : ISharePdfFiles
    {
        internal static readonly byte[] Bytes = "%PDF-synthetic"u8.ToArray();
        private readonly ConcurrentDictionary<Guid, byte[]> staged = new();
        internal ConcurrentQueue<Guid> Attempts { get; } = new();
        internal bool StageSucceeds { get; set; } = true;
        internal string LastBundle { get; private set; } = string.Empty;
        internal TaskCompletionSource? Pause { get; set; }
        internal TaskCompletionSource Paused { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<bool> StageAsync(Guid job, string bundle, CancellationToken token)
        {
            Attempts.Enqueue(job);
            LastBundle = bundle;
            if (!StageSucceeds) return false;
            staged.TryAdd(job, Bytes);
            if (Pause is { } pause)
            {
                Paused.TrySetResult();
                await pause.Task.WaitAsync(token);
            }
            return true;
        }

        public Stream? Open(Guid job) =>
            staged.TryGetValue(job, out var bytes) ? new MemoryStream(bytes, writable: false) : null;

        public Task<int?> ReadPageCountAsync(Guid job, CancellationToken token) =>
            Task.FromResult<int?>(staged.ContainsKey(job) ? 2 : null);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private async Task<Fixture> PrepareAsync(HttpClient client, bool manualOnly = false, bool repeatLinks = false)
    {
        var owner = await accounts.Register(client);
        var path = $"/v1/workspaces/{owner.Workspace}";
        var record = Guid.NewGuid();
        await PostAsync<SavedProfile>(client, $"{path}/profile", Project(record, 0, OldFact, manualOnly: manualOnly));
        var draft = await PostAsync<DraftReference>(client, $"{path}/resumes", new CreateDraft(Guid.NewGuid(), "Private revision",
            null, [new(record, 1, ["name", "overview", "links", "role"])], [HiddenText]));
        var draftPath = $"{path}/resumes/{draft.Id}";
        var snapshot = await GetAsync<DraftSnapshot>(client, draftPath);
        var item = Guid.Parse(Assert.Single(snapshot.Fields, field => field.Target.Key.Value == "overview").Target.Item.Value);
        var original = Guid.Parse(Assert.Single(snapshot.Fields, field => field.Source is null).Target.Item.Value);
        var edited = await PostAsync<DraftReference>(client, $"{draftPath}/commands",
            new EditDraft(Guid.NewGuid(), draft.Version, [new("lock", item, "overview"), new("hide", original, "text"), new("hide", item, "role")],
                new([record], [], [])));
        var design = new DraftDesignDocument(1, "root",
            [new("root", "document", 1, [new("page")]), new("page", "page-layout", 1, [new("body")]),
             new("body", "stack", 1, repeatLinks ? [new("main"), new("spare")] : [new("main")]),
             new("main", "project-record", 1, []) { Item = item, Placement = "main-project" },
             new("spare", "project-record", 1, []) { Item = item, Placement = "spare-project" }], repeatLinks ? [] : ["spare"])
        {
            Captions = [new("spare-project", "overview", HiddenCaption, Hidden: true, Locked: true)],
            PageOverrides = ImmutableDictionary<StyleToken, StyleValue>.Empty.Add(StyleToken.Paper, new StylePaper(PaperSize.Letter))
        };
        await PostAsync<DraftDesignVersion>(client, $"{draftPath}/design", new SaveDraftDesign(Guid.NewGuid(), edited.Version, design));
        return new(owner, path, draft, record, item, $"{draftPath}/revisions");
    }

    private static ProfileEdit Project(Guid record, int version, string overview, Visibility policy = Visibility.Eligible,
        bool manualOnly = false) =>
        new(Guid.NewGuid(), record, version, RecordKind.Project, [new("name", "Synthetic build tools", Visibility.Eligible),
            new("overview", overview, policy, ManualOnly: manualOnly), new("links", "https://example.test/project", Visibility.Eligible),
            new("role", "synthetic-hidden-role", Visibility.Eligible)]);

    internal static async Task<string?> HomepageAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/v1/public/resume", Token);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(Token);
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string path) =>
        Assert.IsType<T>(await client.GetFromJsonAsync<T>(path, Web, Token));

    private static async Task<T> PostAsync<T>(HttpClient client, string path, object request)
    {
        using var response = await client.PostAsJsonAsync(path, request, Web, Token);
        response.EnsureSuccessStatusCode();
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>(Web, Token));
    }

    private static async Task ExpectAsync(HttpClient client, string path, object request, HttpStatusCode status)
    {
        using var response = await client.PostAsJsonAsync(path, request, Web, Token);
        Assert.Equal(status, response.StatusCode);
    }

    private sealed record Fixture(Owner Owner, string Workspace, DraftReference Draft, Guid Record, Guid Item, string Revisions);
}
