using System.Security.Claims;
using System.Text.Encodings.Web;
using Disciplaner.Mcp.Backend;
using Disciplaner.Mcp.OAuth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Disciplaner.Mcp.McpAuth;

/// <summary>
/// Authenticates incoming MCP requests bearing either an OAuth 2.1 access token (dcp_at_...)
/// or a Personal Access Token (dcp_...) by delegating token verification to the Disciplaner
/// backend (/api/mcp/whoami). The MCP server holds no database credentials or signing secrets.
/// </summary>
public sealed class McpTokenAuthenticationHandler(
    IOptionsMonitor<McpTokenAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<McpOptions> mcpOptions)
    : AuthenticationHandler<McpTokenAuthenticationOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var authorization = Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(authorization))
            return AuthenticateResult.NoResult();

        if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var rawToken = authorization["Bearer ".Length..].Trim();
        if (string.IsNullOrEmpty(rawToken))
            return AuthenticateResult.NoResult();

        var backend = Context.RequestServices.GetRequiredService<BackendApiClient>();
        var identityInfo = await backend.WhoAmIAsync(rawToken, Context.RequestAborted);
        if (identityInfo is null)
            return AuthenticateResult.Fail("Invalid, expired, or revoked MCP token.");

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, identityInfo.UserId),
            new(McpTokenDefaults.ScopesClaimType, identityInfo.Scopes),
            new(McpTokenDefaults.TokenNameClaimType, identityInfo.TokenName)
        };
        if (!string.IsNullOrEmpty(identityInfo.ClientId))
            claims.Add(new Claim("client_id", identityInfo.ClientId));

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    /// <summary>
    /// 401 challenge (RFC 9728): points conforming MCP clients at the Protected
    /// Resource Metadata document, which advertises the OAuth 2.1 authorization servers.
    /// </summary>
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        var baseUrl = McpOAuthEndpoints.GetBaseUrl(Request, mcpOptions.Value);
        var metadataUrl = $"{baseUrl}{McpOAuthEndpoints.ProtectedResourcePath}";
        Response.Headers.WWWAuthenticate = $"Bearer resource_metadata=\"{metadataUrl}\"";
        return Task.CompletedTask;
    }
}
