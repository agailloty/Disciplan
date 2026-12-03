using System.Security.Claims;
using System.Text.Encodings.Web;
using Disciplaner.Application.Mcp;
using Disciplaner.Domain.Common;
using Disciplaner.Domain.Interfaces;
using Disciplaner.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Disciplaner.Web.Server.Identity;

public sealed class McpTokenAuthenticationOptions : AuthenticationSchemeOptions
{
}

/// <summary>
/// Authenticates REST API requests bearing either:
/// 1. An MCP OAuth 2.1 Access Token (Authorization: Bearer dcp_at_...)
/// 2. An MCP Personal Access Token (Authorization: Bearer dcp_...)
/// Builds the same ClaimsPrincipal shape as the JWT flow (ClaimTypes.NameIdentifier),
/// so the existing per-project role matrix applies without modification.
/// </summary>
public sealed class McpTokenAuthenticationHandler(
    IOptionsMonitor<McpTokenAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<McpBackendOptions> mcpOptions)
    : AuthenticationHandler<McpTokenAuthenticationOptions>(options, logger, encoder)
{
    /// <summary>Minimum delay between two LastUsedAt flushes for the same token.</summary>
    public static readonly TimeSpan LastUsedFlushInterval = TimeSpan.FromMinutes(5);

    /// <summary>MemoryCache key prefix gating LastUsedAt writes: prefix + token id.</summary>
    public const string LastUsedCacheKeyPrefix = "mcp-lastuse-";
    public const string OAuthLastUsedCacheKeyPrefix = "mcp-oauth-lastuse-";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!mcpOptions.Value.Enabled)
            return AuthenticateResult.Fail("MCP authentication is disabled.");

        var authorization = Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(authorization) ||
            !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var rawToken = authorization["Bearer ".Length..].Trim();
        if (string.IsNullOrEmpty(rawToken))
            return AuthenticateResult.NoResult();

        var uow = Context.RequestServices.GetRequiredService<IUnitOfWork>();
        var users = Context.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var now = DateTime.UtcNow;

        // ── 1. Check for OAuth 2.1 Access Token (dcp_at_...) ────────────────
        if (rawToken.StartsWith(McpOAuthSecurity.AccessTokenPrefix, StringComparison.Ordinal))
        {
            var tokenHash = McpOAuthSecurity.Sha256(rawToken);
            var oauthToken = await uow.McpOAuth.GetTokenByAccessHashAsync(tokenHash, Context.RequestAborted);

            if (oauthToken is null || !oauthToken.IsAccessTokenActive(now))
                return AuthenticateResult.Fail("Invalid, expired, or revoked MCP OAuth access token.");

            var user = await users.FindByIdAsync(oauthToken.UserId);
            if (user is null || !user.IsActive)
                return AuthenticateResult.Fail("Account is inactive or missing.");

            var client = await uow.McpOAuth.GetClientByIdAsync(oauthToken.ClientId, Context.RequestAborted);
            var clientName = client?.ClientName ?? oauthToken.ClientId;

            var oauthClaims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, oauthToken.UserId),
                new(McpAuthConstants.ScopesClaimType, oauthToken.Scope),
                new(McpAuthConstants.TokenNameClaimType, clientName),
                new("client_id", oauthToken.ClientId)
            };

            var oauthIdentity = new ClaimsIdentity(oauthClaims, Scheme.Name);
            var oauthPrincipal = new ClaimsPrincipal(oauthIdentity);

            oauthToken.RecordUse(now);
            var cache = Context.RequestServices.GetService<IMemoryCache>();
            var lastUseKey = cache is null ? null : OAuthLastUsedCacheKeyPrefix + oauthToken.Id;
            if (lastUseKey is null || !cache!.TryGetValue(lastUseKey, out _))
            {
                await uow.SaveChangesAsync(Context.RequestAborted);
                cache?.Set(lastUseKey!, now, new MemoryCacheEntryOptions
                {
                    SlidingExpiration = LastUsedFlushInterval
                });
            }

            return AuthenticateResult.Success(new AuthenticationTicket(oauthPrincipal, Scheme.Name));
        }

        // ── 2. Check for Personal Access Token (dcp_...) ─────────────────────
        if (rawToken.Length <= McpTokenSecurity.RawPrefix.Length)
            return AuthenticateResult.NoResult();

        var hash = McpTokenSecurity.HashOf(rawToken);
        if (hash is null)
            return AuthenticateResult.NoResult();

        var token = await uow.McpTokens.GetByHashAsync(hash, Context.RequestAborted);
        if (token is null || !token.IsActive(now))
            return AuthenticateResult.Fail("Invalid or revoked MCP token.");

        var patUser = await users.FindByIdAsync(token.UserId);
        if (patUser is null || !patUser.IsActive)
            return AuthenticateResult.Fail("Account is inactive or missing.");

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, token.UserId),
            new(McpAuthConstants.ScopesClaimType, token.Scopes),
            new(McpAuthConstants.TokenNameClaimType, token.Name)
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);

        token.RecordUse(now);

        var memCache = Context.RequestServices.GetService<IMemoryCache>();
        var patLastUseKey = memCache is null ? null : LastUsedCacheKeyPrefix + token.Id;
        if (patLastUseKey is null || !memCache!.TryGetValue(patLastUseKey, out _))
        {
            await uow.SaveChangesAsync(Context.RequestAborted);
            memCache?.Set(patLastUseKey!, now, new MemoryCacheEntryOptions
            {
                SlidingExpiration = LastUsedFlushInterval
            });
        }

        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
