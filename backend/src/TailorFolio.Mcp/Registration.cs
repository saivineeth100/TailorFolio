using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Authentication;
using TailorFolio.Application.Grants;
using TailorFolio.Mcp.Tools;

namespace TailorFolio.Mcp;

public static class Registration
{
    public static void AddTailorFolioMcp(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var config = provider.GetRequiredService<IConfiguration>();
            return new ResourceServer(config["Mcp:Issuer"] ?? "", config["Mcp:Resource"] ?? "");
        });
        services.AddHttpContextAccessor();
        services.AddAuthentication().AddJwtBearer().AddMcp(options =>
            options.ForwardAuthenticate = JwtBearerDefaults.AuthenticationScheme);
        services.AddOptions<McpAuthenticationOptions>(McpAuthenticationDefaults.AuthenticationScheme)
            .Configure<ResourceServer>((options, server) =>
            {
                if (!server.Enabled) return;
                options.ResourceMetadataUri = new Uri(new Uri(server.Audience), "/.well-known/oauth-protected-resource/mcp");
                options.ResourceMetadata = new ProtectedResourceMetadata
                {
                    Resource = server.Audience,
                    AuthorizationServers = [server.Issuer],
                    BearerMethodsSupported = ["header"],
                    ScopesSupported = Discovery.Scopes
                };
            });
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
        // Let the SDK accept both server/discover and initialize on the same stateless endpoint.
        services.AddMcpServer()
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<CatalogTools>()
            .WithTools<TailoringTools>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
                Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
            })
            .WithTools<DraftTools>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
            })
            .WithRequestFilters(filters => filters.AddListToolsFilter(Discovery.Tools))
            .WithListResourcesHandler(CatalogResources.ListAsync)
            .WithListResourceTemplatesHandler(CatalogResources.TemplatesAsync)
            .WithReadResourceHandler(CatalogResources.ReadAsync)
            .WithListPromptsHandler(Discovery.PromptsAsync)
            .WithGetPromptHandler(Discovery.PromptAsync);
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

    public static void MapTailorFolioMcp(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMcp("/mcp").RequireAuthorization(policy => policy
            .AddAuthenticationSchemes(McpAuthenticationDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(async context => context.Resource is HttpContext http &&
                (await Discovery.ActionsAsync(http, http.RequestAborted)).Count > 0));
    }
}
