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
        var deploy = Path.GetFullPath("../../../../../../deploy", AppContext.BaseDirectory);
        foreach (var script in new[] { "api-access.sql", "worker.sql" })
        {
            var sql = await File.ReadAllTextAsync(Path.Combine(deploy, script), token);
            await identity.Database.ExecuteSqlRawAsync(sql, token);
        }
        accounts = new NpgsqlConnectionStringBuilder(connection)
        {
            Options = "-c role=tailorfolio_api",
            MaxPoolSize = 1
        }.ConnectionString;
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
