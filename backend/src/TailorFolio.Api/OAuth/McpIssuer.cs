using System.Security.Cryptography;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using TailorFolio.Mcp;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace TailorFolio.Api.OAuth;

internal static class McpIssuer
{
    internal static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(10);
    internal const string RegistrationLimit = "mcp-registration";

    internal static void AddMcpIssuer(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("Mcp");
        if (!Uri.TryCreate(settings["Issuer"], UriKind.Absolute, out var issuer) ||
            issuer.Scheme != Uri.UriSchemeHttps || issuer.UserInfo.Length != 0 ||
            issuer.GetLeftPart(UriPartial.Authority) + "/" != settings["Issuer"] ||
            settings["Resource"] != new Uri(issuer, "mcp").AbsoluteUri ||
            settings["KeyDirectory"] is not { Length: > 0 } directory || !Path.IsPathFullyQualified(directory))
            throw new InvalidOperationException("Local MCP requires an HTTPS origin ending in /, its mcp resource and an absolute key directory.");

        var audience = settings["Resource"]!;
        var signing = LoadKey(directory, "signing");
        var encryption = LoadKey(directory, "encryption");
        builder.Logging.AddFilter("OpenIddict", LogLevel.Warning);
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddFixedWindowLimiter(RegistrationLimit, limiter =>
            {
                limiter.PermitLimit = 30;
                limiter.Window = TimeSpan.FromMinutes(1);
            });
        });
        builder.Services.AddOpenIddict().AddServer(options =>
        {
            options.SetIssuer(issuer)
                .SetConfigurationEndpointUris(".well-known/oauth-authorization-server", ".well-known/openid-configuration")
                .SetJsonWebKeySetEndpointUris("oauth/jwks")
                .SetAuthorizationEndpointUris("oauth/authorize")
                .SetTokenEndpointUris("oauth/token")
                .SetRevocationEndpointUris("oauth/revoke")
                .AllowAuthorizationCodeFlow().AllowRefreshTokenFlow().RequireProofKeyForCodeExchange()
                .RegisterScopes(Discovery.Scopes)
                .RegisterResources(audience, audience + "/")
                .AddSigningKey(signing).AddEncryptionKey(encryption)
                .DisableAccessTokenEncryption()
                .SetAccessTokenLifetime(AccessLifetime)
                .SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(2))
                .SetRefreshTokenReuseLeeway(TimeSpan.Zero);
            options.Configure(server =>
            {
                server.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain);
                server.Scopes.Remove(Scopes.OpenId);
                server.ResponseModes.IntersectWith([ResponseModes.Query]);
                server.ClientAuthenticationMethods.Remove(ClientAuthenticationMethods.PrivateKeyJwt);
                server.ClientAuthenticationMethods.Add("none");
            });
            options.AddEventHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>(handler =>
                handler.UseInlineHandler(context =>
                {
                    context.Metadata["registration_endpoint"] = new Uri(issuer, "oauth/register").AbsoluteUri;
                    return ValueTask.CompletedTask;
                }));
            options.UseAspNetCore().EnableAuthorizationEndpointPassthrough().EnableTokenEndpointPassthrough();
        });

        // Use the same validator as external issuers, without a loopback discovery request.
        builder.Services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.Configuration = new() { Issuer = issuer.AbsoluteUri };
            options.Configuration.SigningKeys.Add(signing);
            var bind = options.Events.OnTokenValidated;
            options.Events.OnTokenValidated = async context =>
            {
                var tokens = context.HttpContext.RequestServices.GetRequiredService<IOpenIddictTokenManager>();
                var cancellation = context.HttpContext.RequestAborted;
                if (context.Principal?.GetTokenId() is not { } id ||
                    await tokens.FindByIdAsync(id, cancellation) is not { } entry ||
                    !await tokens.HasStatusAsync(entry, Statuses.Valid, cancellation))
                {
                    context.Fail("Inactive access token.");
                    return;
                }
                await bind(context);
            };
        });
    }

    private static RsaSecurityKey LoadKey(string directory, string name)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name + ".key");
        using var rsa = RSA.Create(3072);
        if (!File.Exists(path))
        {
            // Publish a complete key exactly once. Never replace a damaged or concurrently created key.
            var temporary = path + "." + Guid.NewGuid();
            var file = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) file.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(temporary, file)) stream.Write(rsa.ExportPkcs8PrivateKey());
            File.Move(temporary, path);
        }
        rsa.ImportPkcs8PrivateKey(File.ReadAllBytes(path), out _);
        var key = new RsaSecurityKey(rsa.ExportParameters(true));
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }

    internal static void UseMcpIssuer(this WebApplication app, bool enabled)
    {
        if (enabled)
        {
            app.UseRateLimiter();
            app.Use(async (context, next) =>
            {
                await next(context);
                var request = context.Request;
                if (!HttpMethods.IsPost(request.Method)) return;

                // Use fixed labels only. URLs, redirect locations and request bodies can contain credentials.
                var stage = request.Path.Value switch
                {
                    "/oauth/authorize" => "authorization",
                    "/oauth/token" => "token",
                    "/mcp" or "/mcp/" when request.Headers.ContainsKey("Authorization") => "MCP request",
                    _ => null
                };
                if (stage == null) return;
                var error = context.GetOpenIddictServerResponse()?.Error switch
                {
                    Errors.AccessDenied => Errors.AccessDenied,
                    Errors.InvalidClient => Errors.InvalidClient,
                    Errors.InvalidGrant => Errors.InvalidGrant,
                    Errors.InvalidScope => Errors.InvalidScope,
                    Errors.InvalidTarget => Errors.InvalidTarget,
                    Errors.InvalidRequest => Errors.InvalidRequest,
                    null => "none",
                    _ => "other"
                };
                app.Logger.LogInformation(new EventId(1002, "McpConnection"),
                    "MCP connection {Stage} returned HTTP {Status} with OAuth error {Error}",
                    stage, context.Response.StatusCode, error);
            });
        }
        app.UseWhen(context => context.Request.Path.StartsWithSegments("/oauth") ||
            context.Request.Path == "/.well-known/oauth-authorization-server" ||
            context.Request.Path == "/.well-known/openid-configuration", branch =>
        {
            branch.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedProto });
            branch.Use(async (context, next) =>
            {
                var request = context.Request;
                if (!enabled || !request.IsHttps || "https://" + request.Host + "/" != app.Configuration["Mcp:Issuer"])
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
                var headers = context.Response.Headers;
                headers.CacheControl = "no-store";
                headers["Referrer-Policy"] = "no-referrer";
                headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'";
                await next(context);
            });
        });
    }
}
