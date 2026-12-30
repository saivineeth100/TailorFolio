using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Api.IntegrationTests;

[Collection("Account lifecycle")]
public sealed class Operations(IntegrationHost host)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly Change Paper = new("paper", "A4");

    internal AccountContext Independent(string role = "tailorfolio_api")
    {
        using var scope = host.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<AccountContext>().Database.GetConnectionString();
        var options = new NpgsqlConnectionStringBuilder(connection) { Pooling = false };
        options.Options = $"-c role={role}";
        return new AccountContext(new DbContextOptionsBuilder<AccountContext>().UseNpgsql(options.ConnectionString).Options);
    }

    internal async Task<Owner> Register(HttpClient client)
    {
        await new Accounts(host).Register(client);
        var session = await client.GetFromJsonAsync<JsonElement>("/v1/auth/session", Token);
        var workspace = await client.GetFromJsonAsync<JsonElement>("/v1/workspaces/current", Token);
        return new Owner(session.GetProperty("userId").GetString()!, workspace.GetProperty("id").GetGuid(), "web");
    }

    private async Task<Outcome> Save(Owner owner, Guid key, long version)
    {
        await using var db = Independent();
        return await new OperationsStore(db, TimeProvider.System).ExecuteAsync(owner, new Batch(key, version, [Paper]), Token);
    }

    [Fact]
    public async Task ReusedContextTracksDefaultsAcrossIndependentEdits()
    {
        using var client = Accounts.Client(host);
        var owner = await Register(client);
        await using var db = Independent();
        var store = new OperationsStore(db, TimeProvider.System);
        var initial = new Batch(Guid.NewGuid(), 0, [new("paper", "letter")]);
        Assert.Equal(1, (await store.ExecuteAsync(owner, initial, Token)).Result?.Version);
        await using (var tx = await db.Database.BeginTransactionAsync(Token))
        {
            await db.SetOwnerAsync(owner.Actor, Token);
            Assert.Equal("letter", (await db.Defaults.SingleAsync(Token)).Paper);
            await tx.CommitAsync(Token);
        }

        Assert.Equal(2, (await Save(owner, Guid.NewGuid(), 1)).Result?.Version);
        var edit = new Batch(Guid.NewGuid(), 2, [new("orientation", "landscape")]);
        Assert.Equal(3, (await store.ExecuteAsync(owner, edit, Token)).Result?.Version);
        Assert.Equal(new Settings(3, "a4", "landscape"), await store.ReadAsync(owner, Token));
        await using var check = await db.Database.BeginTransactionAsync(Token);
        await db.SetOwnerAsync(owner.Actor, Token);
        Assert.Equal(new PrintDefaults(owner.Workspace, 3, "a4", "landscape"), await db.Defaults.SingleAsync(Token));
    }

    [Fact]
    public async Task ConcurrentRevocationBlocksAndDeniesWorkspaceWriteWithoutDeadlock()
    {
        using var client = Accounts.Client(host);
        var owner = await Register(client);
        using var scope = host.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<AccountContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var target = await users.FindByIdAsync(owner.Actor);
        Assert.NotNull(target);

        await using var writer = Independent();
        await writer.Database.OpenConnectionAsync(Token);
        var writerPid = ((NpgsqlConnection)writer.Database.GetDbConnection()).ProcessID;
        await using var tx = await admin.Database.BeginTransactionAsync(Token);
        await admin.LockActiveAdminsAsync(TimeProvider.System.GetUtcNow(), Token);
        // Pause revocation at the membership lock before Identity updates the user.
        await admin.Database.ExecuteSqlAsync($"""
            SELECT 1 FROM "AspNetUserRoles" WHERE "UserId" = {owner.Actor} AND "RoleId" = 'User' FOR UPDATE
            """, Token);
        var store = new OperationsStore(writer, TimeProvider.System);
        var write = store.ExecuteAsync(owner, new Batch(Guid.NewGuid(), 0, [Paper]), Token);

        await WaitForBlockAsync(admin, writerPid, write);
        Assert.True((await users.RemoveFromRoleAsync(target, "User")).Succeeded);
        await tx.CommitAsync(Token);
        Assert.Equal(new Outcome(null, "NOT_FOUND"), await write);
        Assert.False(await users.IsInRoleAsync(target, "User"));
        await using var check = await writer.Database.BeginTransactionAsync(Token);
        await writer.SetOwnerAsync(owner.Actor, Token);
        Assert.False(await writer.Defaults.AnyAsync(Token));
        Assert.False(await writer.Receipts.AnyAsync(Token));
    }

    private static async Task WaitForBlockAsync(AccountContext blocker, int writerPid, Task write)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!await blocker.Database.SqlQuery<bool>($"""
            SELECT pg_backend_pid() = ANY(pg_blocking_pids({writerPid})) AS "Value"
            """).SingleAsync(timeout.Token))
        {
            Assert.False(write.IsCompleted);
            await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
        }
    }

    [Fact]
    public async Task ConcurrentRetriesAndCompetingVersions()
    {
        using var client = Accounts.Client(host);
        var owner = await Register(client);
        var key = Guid.NewGuid();
        var pair = await Task.WhenAll(Save(owner, key, 0), Save(owner, key, 0));
        Assert.NotNull(pair[0].Result);
        Assert.Equal(pair[0], pair[1]);
        var edits = await Task.WhenAll(Save(owner, Guid.NewGuid(), 1), Save(owner, Guid.NewGuid(), 1));
        Assert.Single(edits, e => e.Error == "VERSION_MISMATCH");
        Assert.Single(edits, e => e.Result?.Version == 2);
        Assert.Equal(pair[0], await Save(owner, key, 0));
        await using var db = Independent("audit_reader");
        await using var tx = await db.Database.BeginTransactionAsync(Token);
        await db.SetOwnerAsync(owner.Actor, Token);
        Assert.Equal(2, await db.Receipts.CountAsync(Token));
        Assert.Equal(2, await db.Events.CountAsync(Token));
        Assert.Equal(2, await db.Audits.CountAsync(Token));
        Assert.Equal(2, (await db.Defaults.SingleAsync(Token)).Version);
    }

    [Fact]
    public async Task HttpRecoveryIsPrivateAndBatchesAreAtomic()
    {
        using var client = Accounts.Client(host);
        var owner = await Register(client);
        var key = Guid.NewGuid();
        var path = $"/v1/workspaces/{owner.Workspace}/print-defaults";
        Assert.Equal(Settings.Initial, await client.GetFromJsonAsync<Settings>(path, Token));
        async Task Verify(Batch batch, int status, string error)
        {
            using var response = await client.PostAsJsonAsync(path, batch, Token);
            Assert.Equal(status, (int)response.StatusCode);
            Assert.Equal(error, (await response.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("code").GetString());
        }
        await Verify(new(key, null, [Paper]), 428, "VERSION_REQUIRED");
        await Verify(new(Guid.Empty, 0, [Paper]), 422, "INVALID_CHANGE");
        await Verify(new(key, 0, [Paper, new("unknown", "x")]), 422, "INVALID_CHANGE");
        Assert.Equal(Settings.Initial, await client.GetFromJsonAsync<Settings>(path, Token));
        using var saved = await client.PostAsJsonAsync(path, new Batch(key, 0, [Paper]), Token);
        var result = await saved.Content.ReadFromJsonAsync<Receipt>(Token);
        Assert.Equal(1, result!.Version);
        await Verify(new(key, 0, [new("paper", "letter")]), 409, "KEY_REUSED");
        await Verify(new(key, 1, [Paper]), 409, "KEY_REUSED");
        await Verify(new(Guid.NewGuid(), 0, [Paper]), 412, "VERSION_MISMATCH");
        using var replay = await client.PostAsJsonAsync(path, new Batch(key, 0, [new("paper", " a4 ")]), Token);
        Assert.Equal(result, await replay.Content.ReadFromJsonAsync<Receipt>(Token));
        var recovery = "/v1/operations/" + result.Id;
        Assert.Equal(result, await client.GetFromJsonAsync<Receipt>(recovery, Token));
        using var other = Accounts.Client(host);
        var otherOwner = await Register(other);
        using var denied = await other.PostAsJsonAsync(path, new Batch(key, 0, [Paper]), Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.NotNull((await Save(otherOwner, key, 0)).Result);
        await using var api = Independent();
        var deniedRead = await Assert.ThrowsAsync<PostgresException>(() => api.Work.ToListAsync(Token));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, deniedRead.SqlState);
        var deniedSchedule = await Assert.ThrowsAsync<PostgresException>(() =>
            new WorkerSchedule(api, TimeProvider.System).DueAsync(Token));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, deniedSchedule.SqlState);
        await using var db = Independent("audit_reader");
        await using var tx = await db.Database.BeginTransactionAsync(Token);
        Assert.Empty(await db.Receipts.ToListAsync(Token));
        await db.SetOwnerAsync(otherOwner.Actor, Token);
        Assert.Equal(otherOwner.Workspace, (await db.Receipts.SingleAsync(Token)).WorkspaceId);
        Assert.Equal(otherOwner.Workspace, (await db.Events.SingleAsync(Token)).WorkspaceId);
        Assert.Equal(otherOwner.Workspace, (await db.Audits.SingleAsync(Token)).WorkspaceId);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(recovery, Token)).StatusCode);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task ClaimSkipsALockedEarlierJob()
    {
        using var client = Accounts.Client(host);
        var owner = await Register(client);
        var first = Assert.IsType<Receipt>((await Save(owner, Guid.NewGuid(), 0)).Result);
        var latest = Assert.IsType<Receipt>((await Save(owner, Guid.NewGuid(), 1)).Result);
        await using var worker = Independent("tailorfolio_worker");
        await using var blocker = Independent("tailorfolio_worker");
        var queue = new WorkQueue(worker, new Clock());
        await queue.DispatchAsync(owner, Token);

        await using var tx = await blocker.Database.BeginTransactionAsync(Token);
        await blocker.SetOwnerAsync(owner.Actor, Token);
        // An unchanged value takes the row lock without changing eligibility.
        Assert.Equal(1, await blocker.Work.Where(row => row.Id == first.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Attempt, row => row.Attempt), Token));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var lease = Assert.IsType<Lease>(await queue.ClaimAsync(owner, "other", timeout.Token));
        Assert.Equal(latest.Id, lease.Id);
        await tx.RollbackAsync(Token);
        Assert.True(await queue.CompleteAsync(lease, Guid.NewGuid(), Token));
        Assert.Null(await queue.ClaimAsync(owner, "retry", Token));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExpiryWhileWaitingOnWorkLockPreventsActivationAndRetry(bool complete)
    {
        using var client = Accounts.Client(host);
        var owner = await Register(client);
        Assert.NotNull((await Save(owner, Guid.NewGuid(), 0)).Result);
        await using var worker = Independent("tailorfolio_worker");
        await worker.Database.OpenConnectionAsync(Token);
        var pid = ((NpgsqlConnection)worker.Database.GetDbConnection()).ProcessID;
        var clock = new Clock();
        var queue = new WorkQueue(worker, clock);
        await queue.DispatchAsync(owner, Token);
        var lease = Assert.IsType<Lease>(await queue.ClaimAsync(owner, "first", Token));

        await using var blocker = Independent("tailorfolio_worker");
        await using var tx = await blocker.Database.BeginTransactionAsync(Token);
        await blocker.SetOwnerAsync(owner.Actor, Token);
        Assert.Equal(1, await blocker.Work.Where(w => w.Id == lease.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(w => w.Attempt, w => w.Attempt), Token));
        var completion = complete ? queue.CompleteAsync(lease, Guid.NewGuid(), Token) : null;
        var transition = completion ?? queue.FailAsync(lease, Token);
        await WaitForBlockAsync(blocker, pid, transition);
        clock.Now += TimeSpan.FromMinutes(3);
        await tx.CommitAsync(Token);
        await transition;
        if (completion is not null) Assert.False(await completion);

        await using var check = await blocker.Database.BeginTransactionAsync(Token);
        await blocker.SetOwnerAsync(owner.Actor, Token);
        var expired = await blocker.Work.SingleAsync(Token);
        Assert.Equal("running", expired.State);
        Assert.Null(expired.Result);
        Assert.Equal(lease.Token, expired.LeaseToken);
        Assert.Equal(2, (await queue.ClaimAsync(owner, "replacement", Token))?.Attempt);
    }

    [Fact]
    public async Task ExpiredUploadStaysPrivateAndOnlyReplacementActivates()
    {
        using var client = Accounts.Client(host);
        var owner = await Register(client);
        Assert.NotNull((await Save(owner, Guid.NewGuid(), 0)).Result);
        await using var db = Independent("tailorfolio_worker");
        var clock = new Clock();
        var schedule = new WorkerSchedule(db, clock);
        Assert.Contains(owner, await schedule.DueAsync(Token));
        Assert.True((await schedule.MeasureAsync(Token)).Depth > 0);
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var storage = new Infrastructure.PrivateObjects(directory.FullName);
            var queue = new WorkQueue(db, clock);
            await queue.DispatchAsync(owner, Token);
            var first = Assert.IsType<Lease>(await queue.ClaimAsync(owner, "first", Token));
            var abandoned = await storage.StageAsync(first, Token);
            Assert.DoesNotContain(owner, await schedule.DueAsync(Token));
            clock.Now += TimeSpan.FromMinutes(3);
            Assert.Contains(owner, await schedule.DueAsync(Token));
            Assert.True((await schedule.MeasureAsync(Token)).Expired > 0);
            Assert.True(await new Processor(queue).RunOnceAsync(owner, "second", storage.StageAsync, Token));
            Assert.False(await queue.CompleteAsync(first, abandoned, Token));
            Assert.DoesNotContain(owner, await schedule.DueAsync(Token));
            await using var tx = await db.Database.BeginTransactionAsync(Token);
            await db.SetOwnerAsync(owner.Actor, Token);
            var active = await db.Work.SingleAsync(Token);
            Assert.Equal("ready", active.State);
            Assert.NotEqual(abandoned, active.Result);
            Assert.Equal(2, directory.GetFiles().Length);
            if (!OperatingSystem.IsWindows())
            {
                foreach (var file in directory.GetFiles())
                    Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, file.UnixFileMode);
            }
            await storage.SweepAsync(schedule.FinishedAsync, clock, Token);
            var remaining = Assert.Single(directory.GetFiles(), file => file.Name != ".last-sweep");
            Assert.Equal($"{first.Id:N}.{active.Result:N}", remaining.Name);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData("revoked")]
    [InlineData("stale")]
    [InlineData("retry")]
    [InlineData("abandoned")]
    [InlineData("success")]
    public async Task LeaseFencesLateAndUnauthorizedResults(string scenario)
    {
        using var client = Accounts.Client(host);
        var owner = await Register(client);
        var key = Guid.NewGuid();
        Assert.NotNull((await Save(owner, key, 0)).Result);
        await using var db = Independent("tailorfolio_worker");
        await using var second = Independent("tailorfolio_worker");
        var clock = new Clock();
        var queue = new WorkQueue(db, clock);
        var rival = new WorkQueue(second, clock);
        await Task.WhenAll(queue.DispatchAsync(owner, Token), rival.DispatchAsync(owner, Token));
        var claims = await Task.WhenAll(queue.ClaimAsync(owner, "a", Token), rival.ClaimAsync(owner, "b", Token));
        var first = Assert.Single(claims.OfType<Lease>());
        clock.Now += TimeSpan.FromHours(1);
        Assert.False(await queue.CompleteAsync(first, Guid.NewGuid(), Token));
        var lease = await queue.ClaimAsync(owner, "c", Token);
        Assert.Equal(2, lease!.Attempt);
        Assert.False(await rival.CompleteAsync(lease with { Worker = "wrong" }, Guid.NewGuid(), Token));
        Assert.False(await rival.CompleteAsync(lease with { Token = Guid.NewGuid() }, Guid.NewGuid(), Token));
        Assert.False(await rival.CompleteAsync(first, Guid.NewGuid(), Token));
        if (scenario == "revoked")
        {
            await using var admin = Independent();
            await admin.UserRoles.Where(r => r.UserId == owner.Actor).ExecuteDeleteAsync(Token);
            Assert.Null((await Save(owner, key, 0)).Result);
        }
        if (scenario == "stale") Assert.NotNull((await Save(owner, Guid.NewGuid(), 1)).Result);
        if (scenario is "retry" or "abandoned")
        {
            await queue.FailAsync(lease, Token);
            Assert.Null(await queue.ClaimAsync(owner, "c", Token));
            clock.Now += TimeSpan.FromHours(1);
            var final = await queue.ClaimAsync(owner, "d", Token);
            Assert.Equal(3, final!.Attempt);
            if (scenario == "retry") await queue.FailAsync(final, Token);
            clock.Now += TimeSpan.FromHours(1);
            Assert.Null(await queue.ClaimAsync(owner, "e", Token));
        }
        var output = Guid.NewGuid();
        Assert.Equal(scenario == "success", await queue.CompleteAsync(lease, output, Token));
        await using var tx = await db.Database.BeginTransactionAsync(Token);
        await db.SetOwnerAsync(owner.Actor, Token);
        var work = await db.Work.SingleAsync(Token);
        Assert.Equal(scenario == "success" ? output : (Guid?)null, work.Result);
        Assert.Equal(scenario == "success" ? "ready" : "failed", work.State);
    }
}
