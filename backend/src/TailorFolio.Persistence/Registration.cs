using Microsoft.Extensions.DependencyInjection;
using TailorFolio.Application.Catalog;
using TailorFolio.Persistence.Catalog;
using TailorFolio.Persistence.Identity;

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

    public static void AddAccountStore(this IServiceCollection services, string connection)
    {
        services.AddDbContext<AccountContext>(options => options.UseNpgsql(connection));
        services.AddIdentityCore<Microsoft.AspNetCore.Identity.IdentityUser>()
            .AddEntityFrameworkStores<AccountContext>();
    }
}
