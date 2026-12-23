using System.Globalization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.AspNetCore;
using TailorFolio.Application.Grants;
using TailorFolio.Mcp.Tools;

namespace TailorFolio.Mcp;

public static class Registration
{
    public static void AddCatalogMcp(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var config = provider.GetRequiredService<IConfiguration>();
            return new ResourceServer(config["Mcp:Issuer"] ?? "", config["Mcp:Resource"] ?? "");
        });
        services.AddHttpContextAccessor();
        services.AddAuthentication().AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<ResourceServer>((options, server) =>
            {
                if (!server.Enabled)
                {
                    options.Events.OnMessageReceived = context =>
                    {
                        context.NoResult();
                        return Task.CompletedTask;
                    };
                    return;
                }
                options.Authority = server.Issuer;
                options.Audience = server.Audience;
                options.MapInboundClaims = false;
                options.SaveToken = false;
                options.IncludeErrorDetails = false;
                options.TokenValidationParameters.ValidIssuer = server.Issuer;
                options.TokenValidationParameters.ValidTypes = ["at+jwt", "application/at+jwt"];
                options.TokenValidationParameters.ClockSkew = TimeSpan.Zero;
                options.TokenValidationParameters.IgnoreTrailingSlashWhenValidatingAudience = false;
                options.Events.OnTokenValidated = context => BindAsync(context, server);
            });
        services.AddMcpServer()
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<CatalogTools>();
    }

    private static Task BindAsync(TokenValidatedContext context, ResourceServer server)
    {
        string? Claim(string name) => context.Principal!.FindAll(name).Select(c => c.Value).ToArray()
            is [var value] ? value : null;
        var actor = Claim("sub");
        var client = Claim("client_id");
        if (Claim("iss") != server.Issuer || Claim("aud") != server.Audience ||
            string.IsNullOrWhiteSpace(actor) || string.IsNullOrWhiteSpace(client) || client == "web" ||
            !Guid.TryParse(Claim("workspace_id"), out var workspace) ||
            !Guid.TryParse(Claim("grant_id"), out var grant) ||
            !int.TryParse(Claim("grant_version"), NumberStyles.None, CultureInfo.InvariantCulture, out var version))
        {
            context.Fail("Missing or ambiguous MCP binding.");
            return Task.CompletedTask;
        }
        var scopes = (Claim("scope") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        context.HttpContext.Features.Set(new Delegation(new(actor, workspace, client), grant, version,
            new DateTimeOffset(context.SecurityToken.ValidTo, TimeSpan.Zero), scopes));
        return Task.CompletedTask;
    }

    internal static async Task<bool> CanListAsync(HttpContext? http, CancellationToken token) =>
        http?.Features.Get<Delegation>() is { } caller &&
        await http.RequestServices.GetRequiredService<IGrants>().AllowsAsync(caller, [new(Permission.Catalog)], token);

    public static void MapCatalogMcp(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMcp("/mcp").RequireAuthorization(policy => policy
            .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(async context => context.Resource is HttpContext http &&
                await CanListAsync(http, http.RequestAborted)));
    }
}
