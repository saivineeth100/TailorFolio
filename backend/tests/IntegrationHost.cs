using System.Collections.Concurrent;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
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
        await identity.Database.ExecuteSqlRawAsync("""
            CREATE ROLE account_runtime;
            GRANT SELECT ON "AspNetRoles" TO account_runtime;
            GRANT SELECT, INSERT, UPDATE, DELETE ON "AspNetUsers", "AspNetUserRoles", "Sessions" TO account_runtime;
            GRANT SELECT, INSERT ON "Workspaces" TO account_runtime;
            GRANT INSERT ON "RoleChanges" TO account_runtime;
            """, token);
        accounts = new NpgsqlConnectionStringBuilder(connection)
        {
            Options = "-c role=account_runtime",
            MaxPoolSize = 1
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureServices(services => services.AddSingleton<IAccountMail>(Inbox))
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
    public string Code(string email) => messages[email];

    public Task SendAsync(string email, string action, string token, CancellationToken cancellation)
    {
        messages[email] = token;
        return Task.CompletedTask;
    }
}
