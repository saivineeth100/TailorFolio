using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Catalog;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Operations;

namespace TailorFolio.Persistence;

public static class Registration
{
    public static IServiceCollection AddCatalog(this IServiceCollection services, string connection)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connection);
        services.AddDbContext<CatalogContext>(options => options.UseNpgsql(connection));
        services.AddScoped<IComponentCatalog, ComponentCatalog>();
        services.AddScoped<ListComponents>();
        return services;
    }

    public static IdentityBuilder AddAccountStore(this IServiceCollection services, string connection)
    {
        services.AddDbContext<AccountContext>(options => options.UseNpgsql(connection, pg => pg.MigrationsHistoryTable("__AccountMigrations")));
        services.AddScoped<IOperations, OperationsStore>();
        return services.AddIdentityCore<IdentityUser>(options => options.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AccountContext>();
    }
}
