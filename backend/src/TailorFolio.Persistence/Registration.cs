using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Drafts;
using TailorFolio.Application.Engagement;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Matching;
using TailorFolio.Application.Operations;
using TailorFolio.Application.Profiles;
using TailorFolio.Application.Proposals;
using TailorFolio.Persistence.Catalog;
using TailorFolio.Persistence.Designs;
using TailorFolio.Persistence.Distribution;
using TailorFolio.Persistence.Drafts;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Matching;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.Persistence;

public static class Registration
{
    /// <summary>Apply the independent histories in order, creating the database on first use.</summary>
    public static async Task InitializeDatabasesAsync(this IServiceProvider services, bool verifyInstallation,
        CancellationToken token)
    {
        var catalog = services.GetRequiredService<CatalogContext>();
        var accounts = services.GetRequiredService<AccountContext>();
        await ApplyAsync(catalog, token);
        await ApplyAsync(accounts, token);

        // Operators check the installation before activating a release. An empty catalog
        // remains valid for ordinary reads and must never trigger automatic reseeding.
        if (verifyInstallation && (!await catalog.BuiltIns.AnyAsync(key => key.Id == "heading" && key.Version == 1, token)
            || !await accounts.Roles.AnyAsync(role => role.Id == "User", token)))
            throw new InvalidOperationException("Required catalog or Identity data is missing.");
    }

    private static async Task ApplyAsync(DbContext context, CancellationToken token)
    {
        // A current production database only requires read access to the history.
        // Npgsql creates a missing database and takes its migration lock in MigrateAsync.
        if (!await context.Database.CanConnectAsync(token) ||
            (await context.Database.GetPendingMigrationsAsync(token)).Any())
            await context.Database.MigrateAsync(token);
    }

    public static IServiceCollection AddCatalog(this IServiceCollection services, string connection)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connection);
        // Validate the shipped catalog before accepting editor or PDF requests.
        _ = TemplatePresets.All;
        services.AddDbContext<CatalogContext>(options => options.UseNpgsql(connection));
        services.AddScoped<IComponentCatalog, ComponentCatalog>();
        services.AddScoped<ListComponents>();
        return services;
    }

    public static IdentityBuilder AddAccountStore(this IServiceCollection services, string connection)
    {
        services.AddDbContext<AccountContext>(options => options.UseNpgsql(connection, pg => pg.MigrationsHistoryTable("__AccountMigrations")));
        services.AddScoped<IGrants, GrantStore>();
        services.AddScoped<IDelegatedDrafts, GrantStore>();
        services.AddScoped<IEvidenceSearch, GrantStore>();
        services.AddScoped<IProposalFields, GrantStore>();
        services.AddSingleton<IProposalGrantWatch, ProposalGrantWatch>();
        services.AddScoped<IProposalStore, GrantStore>();
        services.AddScoped<WorkspaceDirectory>();
        services.AddScoped<IOperations, OperationsStore>();
        services.AddScoped<IMatchingContext, MatchingStore>();
        services.AddScoped<IProfiles, ProfileStore>();
        services.AddScoped<DraftStore>();
        services.AddScoped<IDrafts>(provider => provider.GetRequiredService<DraftStore>());
        services.AddScoped<IDraftDesigns>(provider => provider.GetRequiredService<DraftStore>());
        services.AddScoped<IDesignStudio>(provider => provider.GetRequiredService<DraftStore>());
        services.AddScoped<IPublishedResume, PublishedResumeStore>();
        services.AddScoped<IHomepagePublisher, HomepagePublisher>();
        services.AddScoped<DistributionStore>();
        services.AddScoped<IDistributions>(provider => provider.GetRequiredService<DistributionStore>());
        services.AddScoped<IEngagementReports>(provider => provider.GetRequiredService<DistributionStore>());
        services.AddScoped<IRecipientDistributions>(provider => provider.GetRequiredService<DistributionStore>());
        services.AddScoped<IMeasurementEligibility>(provider => provider.GetRequiredService<DistributionStore>());
        services.AddScoped<IWebMeasurementScopes>(provider => provider.GetRequiredService<DistributionStore>());
        services.AddScoped<IWebMeasurementRequests>(provider => provider.GetRequiredService<DistributionStore>());
        services.AddScoped<IViewerMeasurement>(provider => provider.GetRequiredService<DistributionStore>());
        services.AddScoped<IDraftRevisions>(provider => provider.GetRequiredService<DraftStore>());
        services.AddScoped<IDraftDocuments>(provider => provider.GetRequiredService<DraftStore>());
        services.AddScoped<ICustomComponents, CustomComponentStore>();
        // Token revocation must be visible across API processes and restarts.
        services.AddOpenIddict().AddCore(options =>
            options.DisableEntityCaching().UseEntityFrameworkCore().UseDbContext<AccountContext>());
        return services.AddIdentityCore<IdentityUser>(options => options.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AccountContext>();
    }
}
