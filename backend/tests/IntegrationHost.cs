using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TailorFolio.Persistence.Catalog;

[assembly: AssemblyFixture(typeof(TailorFolio.IntegrationHost))]

namespace TailorFolio;

/// <summary>Each test assembly owns its database, including when API and MCP tests run concurrently.</summary>
public sealed class IntegrationHost : WebApplicationFactory<Api.Controllers.DesignsController>, IAsyncLifetime
{
    private IDistributedApplicationTestingBuilder? appHost;
    private DistributedApplication? resources;
    private string? connection;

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
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:TailorFolio",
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
