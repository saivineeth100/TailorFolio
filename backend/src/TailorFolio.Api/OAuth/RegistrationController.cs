using System.Security.Cryptography;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using OpenIddict.Abstractions;
using TailorFolio.Application.Grants;
using TailorFolio.Mcp;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace TailorFolio.Api.OAuth;

[ApiController, AllowAnonymous, IgnoreAntiforgeryToken, EnableRateLimiting(McpIssuer.RegistrationLimit)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class RegistrationController(IOpenIddictApplicationManager clients, ResourceServer server,
    IConfiguration config) : ControllerBase
{
    internal const string InspectorCallback = "http://127.0.0.1:6274/oauth/callback";

    public sealed record Registration(
        [property: JsonPropertyName("application_type")] string? ApplicationType,
        [property: JsonPropertyName("redirect_uris")] string[]? Redirects,
        [property: JsonPropertyName("token_endpoint_auth_method")] string? Method,
        [property: JsonPropertyName("grant_types")] string[]? Grants,
        [property: JsonPropertyName("response_types")] string[]? Responses);

    [HttpPost("/oauth/register"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Register([FromBody] Registration registration, CancellationToken token)
    {
        // Never rely on a self-reported brand, logo or client URI for consent.
        if (registration.Redirects is not [var callback] || !Allowed(callback, registration))
            return BadRequest(new { error = "invalid_redirect_uri" });
        var method = registration.Method ?? ClientAuthenticationMethods.ClientSecretBasic;
        if (method is not ("none" or "client_secret_post" or "client_secret_basic") ||
            registration.Responses is not (null or ["code"]) ||
            registration.Grants is { } grants && (!grants.Contains("authorization_code") ||
                grants.Any(g => g is not ("authorization_code" or "refresh_token"))))
            return BadRequest(new { error = "invalid_client_metadata" });

        var secret = method == "none" ? null : WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = Guid.NewGuid().ToString("N"),
            ClientSecret = secret,
            ClientType = secret is null ? ClientTypes.Public : ClientTypes.Confidential,
            RedirectUris = { new Uri(callback) },
            Permissions =
            {
                Permissions.Endpoints.Authorization, Permissions.Endpoints.Token, Permissions.Endpoints.Revocation,
                Permissions.GrantTypes.AuthorizationCode, Permissions.ResponseTypes.Code,
                Permissions.Prefixes.Resource + server.Audience, Permissions.Prefixes.Resource + server.Audience + "/"
            }
        };
        var allowed = registration.Grants ?? ["authorization_code"];
        if (allowed.Contains("refresh_token")) descriptor.Permissions.Add(Permissions.GrantTypes.RefreshToken);
        foreach (var scope in Discovery.Scopes) descriptor.Permissions.Add(Permissions.Prefixes.Scope + scope);
        await clients.CreateAsync(descriptor, token);
        var metadata = new Dictionary<string, object>
        {
            ["client_id"] = descriptor.ClientId,
            ["redirect_uris"] = registration.Redirects,
            ["token_endpoint_auth_method"] = method,
            ["grant_types"] = allowed,
            ["response_types"] = new[] { "code" }
        };
        if (secret is not null)
        {
            metadata["client_secret"] = secret;
            metadata["client_secret_expires_at"] = 0;
        }
        return StatusCode(StatusCodes.Status201Created, metadata);
    }

    private bool Allowed(string? callback, Registration registration)
    {
        // The public Inspector listener is local to the browser. Keep exact host, port and path matching.
        if (callback == InspectorCallback)
            return registration is { ApplicationType: "native", Method: "none" };
        return Uri.TryCreate(callback, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
            uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 && uri.AbsoluteUri == callback &&
            (callback is "https://chatgpt.com/connector_platform_oauth_redirect" or "https://claude.ai/api/mcp/auth_callback" ||
                config.GetSection("Mcp:RedirectUris").GetChildren().Any(item => item.Value == callback));
    }
}
