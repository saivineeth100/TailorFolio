using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.AspNetCore;
using TailorFolio.Application.Catalog;
using TailorFolio.Mcp.Tools;

namespace TailorFolio.Mcp;

public static class Registration
{
    public static void AddCatalogMcp(this IServiceCollection services)
    {
        // Token issuance and live grant checks belong to I03.
        services.AddAuthentication().AddBearerToken();
        services.AddMcpServer()
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<CatalogTools>();
    }

    public static void MapCatalogMcp(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMcp("/mcp").RequireAuthorization(policy => policy
            .AddAuthenticationSchemes(BearerTokenDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireClaim("scope", ListComponents.ReadScope));
    }
}
