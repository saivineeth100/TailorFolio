using System.Collections.Concurrent;
using System.Security.Cryptography;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using TailorFolio.Application;
using TailorFolio.Persistence;
using TailorFolio.Persistence.Catalog;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Seeding;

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
        await CheckOwnerSeedAsync(connection, identity, token);
        await identity.GetService<IMigrator>().MigrateAsync(Migration.InitialDatabase, token);
        Assert.Empty(await identity.Database.GetAppliedMigrationsAsync(token));
        await identity.Database.MigrateAsync(token);
        var editor = await identity.Users.AsNoTracking().SingleAsync(u => u.Id == AccountContext.SharedEditorId, token);
        Assert.Equal("demo@user.com", editor.Email);
        var workspace = await identity.Workspaces.AsNoTracking().SingleAsync(w => w.OwnerId == editor.Id, token);
        Assert.Equal("User", await identity.UserRoles.Where(r => r.UserId == editor.Id).Select(r => r.RoleId).SingleAsync(token));

        // Replaying a populated installation must preserve owner state and the original identity.
        var settings = new Persistence.Operations.PrintDefaults(workspace.Id, 1, "letter", "portrait");
        identity.Defaults.Add(settings);
        await identity.SaveChangesAsync(token);
        await identity.Database.MigrateAsync(token);
        Assert.Equal(settings, await identity.Defaults.AsNoTracking().SingleAsync(token));
        Assert.Equal(editor.SecurityStamp, await identity.Users.Where(u => u.Id == editor.Id).Select(u => u.SecurityStamp).SingleAsync(token));
        identity.Defaults.Remove(settings);
        await identity.SaveChangesAsync(token);
        await identity.Database.ExecuteSqlRawAsync("""
            CREATE ROLE audit_reader;
            GRANT SELECT ON "Workspaces", "Defaults", "Receipts", "Events", "Audits" TO audit_reader;
            CREATE ROLE tailorfolio_api LOGIN;
            CREATE ROLE tailorfolio_worker LOGIN;
            """, token);
        await CheckMeasurementMigrationAsync(identity, identity.GetService<IMigrator>(), workspace.Id, token);
        await ApplyDeploymentGrantsAsync(identity, token);
        accounts = new NpgsqlConnectionStringBuilder(connection)
        {
            Options = "-c role=tailorfolio_api",
            MaxPoolSize = 1
        }.ConnectionString;
    }

    private static async Task CheckOwnerSeedAsync(string connection, AccountContext db, CancellationToken token)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAccountStore(connection);
        services.AddScoped<OwnerAccountSeed>();
        await using var provider = services.BuildServiceProvider();
        const string admin = "admin@example.invalid";
        const string editor = "editor@example.invalid";
        var first = Guid.NewGuid() + "!Aa1";
        var second = Guid.NewGuid() + "!Aa1";
        async Task<bool> Seed(string owner, string other, string password)
        {
            await using var scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<OwnerAccountSeed>()
                .CreateAsync(owner, first, other, password, token);
        }

        Assert.False(await Seed(admin, editor, first));
        Assert.False(await Seed(admin, "demo@user.com", second));
        Assert.False(await db.Users.AnyAsync(user => user.Email == admin, token));
        Assert.True(await Seed(admin, editor, second));
        Assert.False(await Seed("second@example.invalid", "another@example.invalid", second));
        Assert.Equal(4, await db.Workspaces.Select(row => row.OwnerId).Distinct().CountAsync(token));
        var administrator = await db.Users.SingleAsync(user => user.Email == admin, token);
        var author = await db.Users.SingleAsync(user => user.Email == editor, token);
        var hasher = new PasswordHasher<IdentityUser>();
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(administrator, administrator.PasswordHash!, first));
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(author, author.PasswordHash!, second));
        Assert.Equal(administrator.Id, await db.UserRoles.Where(row => row.RoleId == "Admin").Select(row => row.UserId).SingleAsync(token));
        Assert.Equal(7, await db.UserRoles.CountAsync(row => row.RoleId == "User", token));
        Assert.True(await db.RoleChanges.AnyAsync(row => row.Target == administrator.Id && row.Allowed, token));
    }

    private static async Task ApplyDeploymentGrantsAsync(AccountContext db, CancellationToken token)
    {
        var deploy = Path.GetFullPath("../../../../../../deploy", AppContext.BaseDirectory);
        foreach (var script in new[] { "api-access.sql", "worker.sql" })
        {
            var sql = await File.ReadAllTextAsync(Path.Combine(deploy, script), token);
            await db.Database.ExecuteSqlRawAsync(sql, token);
        }
    }

    private static async Task CheckMeasurementMigrationAsync(AccountContext db, IMigrator migrator, Guid workspace,
        CancellationToken token)
    {
        const string previous = "20261228111305_InitialAccount";
        var draft = Guid.NewGuid();
        var revision = Guid.NewGuid();
        var distribution = Guid.NewGuid();
        var reference = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        await migrator.MigrateAsync(previous, token);
        await db.Database.ExecuteSqlAsync($$"""
            INSERT INTO "Drafts" ("WorkspaceId", "Id", "Version", "Title", "Created", "RequestFingerprint")
            VALUES ({{workspace}}, {{draft}}, 1, 'Measurement migration fixture', now(), 'migration-fixture');
            INSERT INTO "DraftDesignVersions" ("WorkspaceId", "DraftId", "Version", "SavedDraftVersion", "Document")
            SELECT "WorkspaceId", "Id", 1, 1, '{}'::jsonb FROM "Drafts" WHERE "Id" = {{draft}};
            INSERT INTO "ResumeRevisions"
                ("WorkspaceId", "Id", "DraftId", "Number", "DraftVersion", "DesignVersion", "Created",
                 "RequestId", "RequestFingerprint", "Restoration", "Bundle")
            SELECT "WorkspaceId", {{revision}}, "DraftId", 1, 1, 1, now(),
                {{revision}}, 'migration-fixture', '{}'::jsonb, '{"approved":true}'::jsonb
            FROM "DraftDesignVersions" WHERE "DraftId" = {{draft}} AND "Version" = 1;
            INSERT INTO "ResumeDistributions" ("WorkspaceId", "Id", "Revision", "Reference", "Bundle", "ExpiresAt")
            SELECT "WorkspaceId", {{distribution}}, "Id", {{reference}}, "Bundle", now() + interval '1 hour'
            FROM "ResumeRevisions" WHERE "Id" = {{revision}}
            """, token);
        await db.Database.MigrateAsync(token);
        Assert.True(await db.Database.SqlQuery<bool>($$"""
            SELECT ("MeasurementRequested" = 0 AND "CollectionVersion" = 1
                AND "MeasurementPolicyVersion" IS NULL AND "MeasurementDisabledAt" IS NULL) AS "Value"
            FROM "ResumeDistributions" WHERE "Id" = {{distribution}}
            """).SingleAsync(token));
        await db.Database.ExecuteSqlAsync($$"""
            UPDATE "ResumeDistributions" SET "MeasurementRequested" = 1, "MeasurementPolicyVersion" = 3,
                "MeasurementDisabledAt" = now(), "CollectionVersion" = 2 WHERE "Id" = {{distribution}}
            """, token);
        await ApplyDeploymentGrantsAsync(db, token);
        Assert.True(await db.Database.SqlQuery<bool>(
            $"SELECT to_regclass('public.worker_measurement_links') IS NOT NULL AS \"Value\"").SingleAsync(token));
        var occurrence = Guid.NewGuid();
        var intent = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($$"""
            INSERT INTO "DistributionLinks" ("WorkspaceId", "Distribution", "Occurrence", "Slot", "Destination", "Mode", "ExpiresAt", "Disabled")
            VALUES ({{workspace}}, {{distribution}}, {{occurrence}}, 'fixture', 'https://example.test/', 'Direct', now() + interval '1 hour', false);
            INSERT INTO "WebLinkRequests" ("WorkspaceId", "Distribution", "Occurrence", "Intent", "Revision", "Navigation",
                "PolicyVersion", "CollectionVersion", "ObservedAt", "DetailUntil", "AggregateUntil", "Pending")
            VALUES ({{workspace}}, {{distribution}}, {{occurrence}}, {{intent}}, {{revision}}, {{Guid.NewGuid()}}, 3, 1,
                now(), now() + interval '1 minute', now() + interval '1 hour', true);
            """, token);
        var pending = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(previous, token));
        Assert.Contains("Drain or discard pending web link events", pending.MessageText);
        await db.Database.ExecuteSqlAsync($"DELETE FROM \"WebLinkRequests\" WHERE \"Intent\" = {intent}", token);
        await migrator.MigrateAsync(previous, token);
        Assert.True(await db.Database.SqlQuery<bool>(
            $"SELECT to_regclass('public.worker_measurement_links') IS NULL AS \"Value\"").SingleAsync(token));
        Assert.True(await db.Database.SqlQuery<bool>($$"""
            SELECT ("Reference" = {{reference}} AND "RevokedAt" IS NULL AND "Bundle" = '{"approved":true}'::jsonb)
                AS "Value" FROM "ResumeDistributions" WHERE "Id" = {{distribution}}
            """).SingleAsync(token));
        await db.Database.MigrateAsync(token);
        Assert.Equal(0, await db.Database.SqlQuery<int>($$"""
            SELECT "MeasurementRequested" AS "Value" FROM "ResumeDistributions" WHERE "Id" = {{distribution}}
            """).SingleAsync(token));
        await db.Database.ExecuteSqlAsync($$"""
            DELETE FROM "DistributionLinks" WHERE "WorkspaceId" = {{workspace}} AND "Distribution" = {{distribution}}
                AND "Occurrence" = {{occurrence}};
            DELETE FROM "ResumeDistributions" WHERE "Id" = {{distribution}};
            DELETE FROM "ResumeRevisions" WHERE "Id" = {{revision}};
            DELETE FROM "DraftDesignVersions" WHERE "DraftId" = {{draft}};
            DELETE FROM "Drafts" WHERE "Id" = {{draft}};
            """, token);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IAccountMail>(Inbox);
            if (builder.GetSetting("Mcp:LocalIssuer") == "true") return;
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
