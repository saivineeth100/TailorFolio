using System.Collections.Concurrent;
using System.Security.Cryptography;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using TailorFolio.Application;
using TailorFolio.Persistence.Catalog;
using TailorFolio.Persistence.Identity;

[assembly: AssemblyFixture(typeof(TailorFolio.IntegrationHost))]

namespace TailorFolio;

/// <summary>Each test assembly owns its database, including when API and MCP tests run concurrently.</summary>
public sealed class IntegrationHost : WebApplicationFactory<Api.Controllers.DesignsController>, IAsyncLifetime
{
    private IDistributedApplicationTestingBuilder? appHost;
    private DistributedApplication? resources;
    private string? connection;
    private string? accounts;
    public const string Issuer = "https://issuer.invalid";
    public const string Resource = "https://resource.invalid/mcp";
    public RsaSecurityKey SigningKey { get; } = CreateSigningKey();

    private static RsaSecurityKey CreateSigningKey()
    {
        using var rsa = RSA.Create(2048);
        return new RsaSecurityKey(rsa.ExportParameters(true)) { KeyId = "test" };
    }

    public TestInbox Inbox { get; } = new();

    public async ValueTask InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var token = timeout.Token;
        appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.TailorFolio_AppHost>(
            ["--DatabaseOnly=true"], token);
        resources = await appHost.BuildAsync(token);
        await resources.StartAsync(token);
        await resources.ResourceNotifications.WaitForResourceHealthyAsync("tailorfolio", token);
        connection = await resources.GetConnectionStringAsync("tailorfolio", token)
            ?? throw new InvalidOperationException("Aspire did not supply the test database.");

        // Do not use application configuration for destructive migration checks.
        await using var db = new CatalogContext(new DbContextOptionsBuilder<CatalogContext>()
            .UseNpgsql(connection).Options);
        Assert.False(db.Database.HasPendingModelChanges());
        await db.Database.MigrateAsync(token);
        await db.GetService<IMigrator>().MigrateAsync(Migration.InitialDatabase, token);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync(token));
        await db.Database.MigrateAsync(token);
        await using var identity = new AccountContext(new DbContextOptionsBuilder<AccountContext>()
            .UseNpgsql(connection, pg => pg.MigrationsHistoryTable("__AccountMigrations")).Options);
        Assert.False(identity.Database.HasPendingModelChanges());
        await identity.Database.MigrateAsync(token);
        await identity.GetService<IMigrator>().MigrateAsync(Migration.InitialDatabase, token);
        Assert.Empty(await identity.Database.GetAppliedMigrationsAsync(token));
        const string baseline = "20261222015153_Accounts";
        var migrator = identity.GetService<IMigrator>();
        await migrator.MigrateAsync(baseline, token);
        await identity.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetUsers" ("Id","EmailConfirmed","PhoneNumberConfirmed","TwoFactorEnabled","LockoutEnabled","AccessFailedCount")
            VALUES ('migration-test',false,false,false,false,0);
            INSERT INTO "Workspaces" VALUES (gen_random_uuid(),'migration-test',1);
            """, token);
        await CheckDemoLoginMigrationAsync(identity, migrator, token);
        await CheckDesignMigrationAsync(identity, migrator, token);
        await identity.Database.MigrateAsync(token);
        Assert.Empty(await identity.Receipts.ToListAsync(token));
        await identity.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Defaults" ("WorkspaceId", "Version", "Paper", "Orientation")
            SELECT "Id", 1, 'letter', 'portrait' FROM "Workspaces" WHERE "OwnerId" = 'migration-test';
            """, token);
        Assert.Single(await identity.Defaults.AsNoTracking().ToArrayAsync(token));
        await migrator.MigrateAsync(baseline, token);
        Assert.True(await identity.Workspaces.AnyAsync(w => w.OwnerId == "migration-test", token));
        Assert.False(await identity.Users.AnyAsync(u => u.Id == AccountContext.SharedEditorId, token));
        await identity.Database.MigrateAsync(token);
        await identity.Database.ExecuteSqlRawAsync("""
            CREATE ROLE audit_reader;
            GRANT SELECT ON "Workspaces", "Defaults", "Receipts", "Events", "Audits" TO audit_reader;
            CREATE ROLE account_runtime;
            GRANT SELECT ON "PublishedResume" TO account_runtime;
            GRANT EXECUTE ON FUNCTION public.publish_homepage(uuid, uuid, uuid, uuid) TO account_runtime;
            GRANT SELECT ON "AspNetRoles" TO account_runtime;
            GRANT SELECT, INSERT, UPDATE, DELETE ON "AspNetUsers", "AspNetUserRoles", "Sessions" TO account_runtime;
            GRANT SELECT, INSERT ON "Workspaces" TO account_runtime;
            GRANT INSERT ON "RoleChanges" TO account_runtime;
            GRANT SELECT, INSERT, UPDATE ON "Defaults" TO account_runtime;
            GRANT SELECT, INSERT ON "Receipts" TO account_runtime;
            GRANT SELECT, INSERT ON "ProfileRecords", "ProfileVersions", "ProfileFields" TO account_runtime;
            GRANT SELECT, INSERT ON "JobVersions", "EvidenceVersions", "VocabularyVersions", "TagTerms", "TagLinks" TO account_runtime;
            GRANT SELECT, INSERT, UPDATE ("Revoked", "Version") ON "ClientGrants" TO account_runtime;
            GRANT SELECT, INSERT ON "Drafts", "DraftFields", "WordingOptions" TO account_runtime;
            GRANT SELECT, INSERT, UPDATE ("State", "AppliedVersion", "PreviousReplacement") ON "DraftProposals" TO account_runtime;
            GRANT SELECT, INSERT ON "CustomComponentVersions", "DraftDesignVersions", "DraftPlacements", "DesignLibraryVersions" TO account_runtime;
            GRANT SELECT, INSERT ON "ResumeRevisions", "RevisionSources" TO account_runtime;
            GRANT SELECT, INSERT ON "ResumeDistributions" TO account_runtime;
            GRANT UPDATE ("RevokedAt", "PdfJob", "PdfReady") ON "ResumeDistributions" TO account_runtime;
            GRANT SELECT, INSERT, UPDATE ("Disabled") ON "DistributionLinks" TO account_runtime;
            GRANT UPDATE ("Version", "Pinned", "Preferred", "Excluded", "DesignVersion") ON "Drafts" TO account_runtime;
            GRANT UPDATE ("SourceVersion", "Replacement", "Hidden", "Locked", "Position") ON "DraftFields" TO account_runtime;
            GRANT INSERT ON "Events", "Audits" TO account_runtime;
            """, token);
        var workerSql = Path.GetFullPath("../../../../../../deploy/worker.sql", AppContext.BaseDirectory);
        await identity.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(workerSql, token), token);
        accounts = new NpgsqlConnectionStringBuilder(connection)
        {
            Options = "-c role=account_runtime",
            MaxPoolSize = 1
        }.ConnectionString;
    }

    private static async Task CheckDemoLoginMigrationAsync(AccountContext db, IMigrator migrator, CancellationToken token)
    {
        const string previous = "20261226031023_DraftEditing";
        const string rotation = "20261226090634_DemoLogin";
        await migrator.MigrateAsync(previous, token);
        var editor = db.Users.AsNoTracking().Where(u => u.Id == AccountContext.SharedEditorId);
        var workspace = db.Workspaces.AsNoTracking().Where(w => w.OwnerId == AccountContext.SharedEditorId);
        var original = await editor.SingleAsync(token);
        var workspaceId = await workspace.Select(w => w.Id).SingleAsync(token);

        // Identity permits duplicate emails at the database level even when usernames differ.
        var other = db.Users.Where(u => u.Id == "migration-test");
        await other.ExecuteUpdateAsync(change => change.SetProperty(u => u.NormalizedEmail, "DEMO@USER.COM"), token);
        var conflict = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(rotation, token));
        Assert.Equal("Shared editor login conflicts with another account", conflict.MessageText);
        Assert.Equal(original.SecurityStamp, (await editor.SingleAsync(token)).SecurityStamp);
        Assert.Equal("DEMO@USER.COM", await other.Select(u => u.NormalizedEmail).SingleAsync(token));
        await other.ExecuteUpdateAsync(change => change.SetProperty(u => u.NormalizedEmail, (string?)null), token);

        await migrator.MigrateAsync(rotation, token);
        var updated = await editor.SingleAsync(token);
        Assert.Equal("demo@user.com", updated.Email);
        Assert.Equal(updated.Email, updated.UserName);
        Assert.NotEqual(original.SecurityStamp, updated.SecurityStamp);
        Assert.Equal(workspaceId, await workspace.Select(w => w.Id).SingleAsync(token));

        await migrator.MigrateAsync(previous, token);
        var restored = await editor.SingleAsync(token);
        Assert.Equal(original.Email, restored.Email);
        Assert.Equal(original.PasswordHash, restored.PasswordHash);
        Assert.NotEqual(updated.SecurityStamp, restored.SecurityStamp);
        Assert.Equal(workspaceId, await workspace.Select(w => w.Id).SingleAsync(token));
    }

    private static async Task CheckDesignMigrationAsync(AccountContext db, IMigrator migrator, CancellationToken token)
    {
        const string previous = "20261226090634_DemoLogin";
        var legacy = Guid.NewGuid();
        await migrator.MigrateAsync(previous, token);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Drafts" ("WorkspaceId","Id","Version","Title","Created","RequestFingerprint")
            SELECT "Id", {legacy}, 1, 'Before design persistence', now(), 'migration-test'
            FROM "Workspaces" WHERE "OwnerId" = 'migration-test'
            """, token);
        await db.Database.MigrateAsync(token);
        var design = await db.Database.SqlQuery<int?>($"""
            SELECT "DesignVersion" AS "Value" FROM "Drafts" WHERE "Id" = {legacy}
            """).ToArrayAsync(token);
        Assert.Null(Assert.Single(design));

        await migrator.MigrateAsync(previous, token);
        Assert.Equal(1, await db.Database.SqlQuery<int>($"""
            SELECT "Version" AS "Value" FROM "Drafts" WHERE "Id" = {legacy}
            """).SingleAsync(token));
        await db.Database.MigrateAsync(token);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IAccountMail>(Inbox);
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Configuration = new() { Issuer = Issuer };
                options.Configuration.SigningKeys.Add(SigningKey);
            });
        })
            .UseSetting("Mcp:Issuer", Issuer)
            .UseSetting("Mcp:Resource", Resource)
            .UseSetting("ConnectionStrings:Accounts", accounts!)
            .UseSetting("ConnectionStrings:TailorFolio",
            connection ?? throw new InvalidOperationException("Test database is not ready."));

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            if (resources is not null)
            {
                await resources.DisposeAsync();
            }
            if (appHost is not null)
            {
                await appHost.DisposeAsync();
            }
        }
    }
}

public sealed class TestInbox : IAccountMail
{
    private readonly ConcurrentDictionary<string, string> messages = new();
    public bool HasMessage(string email) => messages.ContainsKey(email);
    public string Code(string email) => messages[email];

    public Task SendAsync(string email, string action, string token, CancellationToken cancellation)
    {
        messages[email] = token;
        return Task.CompletedTask;
    }
}
