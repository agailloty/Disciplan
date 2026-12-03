using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Disciplaner.Application.Interfaces;
using Disciplaner.Application.Mcp;
using Disciplaner.Web.Server.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Disciplaner.Web.Server.Controllers;

/// <summary>
/// Backend endpoints consumed by the standalone Disciplaner MCP server container:
/// token introspection (/api/mcp/whoami) and OAuth 2.1 persistence/validation (/api/mcp/oauth/*).
/// </summary>
[ApiController]
[Route("api/mcp")]
public sealed class McpBackendController : ControllerBase
{
    private readonly McpOAuthService _oauth;
    private readonly IUserAuthenticationService _authService;
    private readonly IOptions<McpBackendOptions> _options;

    public McpBackendController(
        McpOAuthService oauth,
        IUserAuthenticationService authService,
        IOptions<McpBackendOptions> options)
    {
        _oauth = oauth;
        _authService = authService;
        _options = options;
    }

    private IActionResult? CheckEnabledAndSecret()
    {
        if (!_options.Value.Enabled)
            return NotFound();

        var expectedSecret = _options.Value.InternalSecret;
        if (!string.IsNullOrWhiteSpace(expectedSecret))
        {
            var provided = Request.Headers[McpAuthConstants.InternalSecretHeaderName].ToString();
            if (string.IsNullOrEmpty(provided) ||
                !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(expectedSecret),
                    Encoding.UTF8.GetBytes(provided)))
            {
                return Unauthorized(new { error = "invalid_mcp_internal_secret" });
            }
        }

        return null;
    }

    [HttpGet("whoami")]
    [Authorize(AuthenticationSchemes = McpAuthConstants.AuthenticationScheme)]
    [ProducesResponseType(typeof(McpOAuthModels.McpWhoAmIResponse), StatusCodes.Status200OK)]
    public IActionResult WhoAmI()
    {
        var guard = CheckEnabledAndSecret();
        if (guard is not null) return guard;

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("User ID claim not found.");
        var scopes = User.FindFirstValue(McpAuthConstants.ScopesClaimType) ?? string.Empty;
        var tokenName = User.FindFirstValue(McpAuthConstants.TokenNameClaimType) ?? string.Empty;
        var clientId = User.FindFirstValue("client_id");

        return Ok(new McpOAuthModels.McpWhoAmIResponse(userId, scopes, tokenName, clientId));
    }

    [HttpPost("oauth/register")]
    [AllowAnonymous]
    public async Task<IActionResult> RegisterClient(
        [FromBody] McpOAuthModels.ClientRegistrationRequest request,
        CancellationToken ct)
    {
        var guard = CheckEnabledAndSecret();
        if (guard is not null) return guard;

        var (response, error) = await _oauth.RegisterClientAsync(request, ct);
        if (error is not null)
            return BadRequest(new McpOAuthModels.OAuthErrorResponse("invalid_client_metadata", error));

        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("oauth/authorize/validate")]
    [AllowAnonymous]
    public async Task<IActionResult> ValidateAuthorize(
        [FromBody] McpOAuthModels.AuthorizeValidateRequest request,
        CancellationToken ct)
    {
        var guard = CheckEnabledAndSecret();
        if (guard is not null) return guard;

        var (client, normalizedScope, error, errorDesc) = await _oauth.ValidateAuthorizeRequestAsync(
            request.ClientId,
            request.RedirectUri,
            request.ResponseType,
            request.CodeChallenge,
            request.CodeChallengeMethod,
            request.Scope,
            ct);

        var canRedirect = client is not null &&
            !string.IsNullOrWhiteSpace(request.RedirectUri) &&
            client.HasRedirectUri(request.RedirectUri);

        return Ok(new McpOAuthModels.AuthorizeValidateResponse(
            Valid: error is null,
            ClientId: client?.ClientId,
            ClientName: client?.ClientName,
            NormalizedScope: normalizedScope,
            CanRedirectOnError: canRedirect,
            Error: error,
            ErrorDescription: errorDesc));
    }

    [HttpPost("oauth/authorize/approve")]
    [AllowAnonymous]
    public async Task<IActionResult> ApproveAuthorize(
        [FromBody] McpOAuthModels.AuthorizeApproveRequest request,
        CancellationToken ct)
    {
        var guard = CheckEnabledAndSecret();
        if (guard is not null) return guard;

        var (client, normalizedScope, error, errorDesc) = await _oauth.ValidateAuthorizeRequestAsync(
            request.ClientId,
            request.RedirectUri,
            "code",
            request.CodeChallenge,
            request.CodeChallengeMethod,
            request.Scope,
            ct);

        var canRedirect = client is not null &&
            !string.IsNullOrWhiteSpace(request.RedirectUri) &&
            client.HasRedirectUri(request.RedirectUri);

        if (error is not null)
        {
            return Ok(new McpOAuthModels.AuthorizeApproveResponse(
                Approved: false,
                Code: null,
                InvalidCredentials: false,
                ClientId: client?.ClientId,
                ClientName: client?.ClientName,
                NormalizedScope: normalizedScope,
                CanRedirectOnError: canRedirect,
                Error: error,
                ErrorDescription: errorDesc));
        }

        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Ok(new McpOAuthModels.AuthorizeApproveResponse(
                Approved: false,
                Code: null,
                InvalidCredentials: true,
                ClientId: client!.ClientId,
                ClientName: client.ClientName,
                NormalizedScope: normalizedScope,
                CanRedirectOnError: canRedirect,
                Error: "missing_credentials",
                ErrorDescription: "Veuillez saisir votre adresse e-mail et mot de passe."));
        }

        var (success, validUserId, _) = await _authService.ValidateCredentialsAsync(request.Email, request.Password, ct);
        if (!success || string.IsNullOrEmpty(validUserId))
        {
            return Ok(new McpOAuthModels.AuthorizeApproveResponse(
                Approved: false,
                Code: null,
                InvalidCredentials: true,
                ClientId: client!.ClientId,
                ClientName: client.ClientName,
                NormalizedScope: normalizedScope,
                CanRedirectOnError: canRedirect,
                Error: "invalid_credentials",
                ErrorDescription: "Identifiants invalides ou compte inactif."));
        }

        var authCode = await _oauth.CreateAuthorizationCodeAsync(
            clientId: client!.ClientId,
            userId: validUserId,
            redirectUri: request.RedirectUri!,
            scope: normalizedScope!,
            codeChallenge: request.CodeChallenge!,
            codeChallengeMethod: string.IsNullOrWhiteSpace(request.CodeChallengeMethod) ? "S256" : request.CodeChallengeMethod,
            ct: ct);

        return Ok(new McpOAuthModels.AuthorizeApproveResponse(
            Approved: true,
            Code: authCode,
            InvalidCredentials: false,
            ClientId: client.ClientId,
            ClientName: client.ClientName,
            NormalizedScope: normalizedScope,
            CanRedirectOnError: canRedirect,
            Error: null,
            ErrorDescription: null));
    }

    [HttpPost("oauth/token")]
    [AllowAnonymous]
    public async Task<IActionResult> ExchangeToken(
        [FromBody] McpOAuthModels.TokenExchangeRequest request,
        CancellationToken ct)
    {
        var guard = CheckEnabledAndSecret();
        if (guard is not null) return guard;

        if (string.Equals(request.GrantType, "authorization_code", StringComparison.Ordinal))
        {
            var (response, error, errorDesc) = await _oauth.ExchangeAuthorizationCodeAsync(
                request.ClientId, request.ClientSecret, request.Code, request.RedirectUri, request.CodeVerifier, ct);

            if (error is not null)
                return BadRequest(new McpOAuthModels.OAuthErrorResponse(error, errorDesc));

            return Ok(response);
        }

        if (string.Equals(request.GrantType, "refresh_token", StringComparison.Ordinal))
        {
            var (response, error, errorDesc) = await _oauth.RefreshTokenAsync(
                request.ClientId, request.ClientSecret, request.RefreshToken, request.Scope, ct);

            if (error is not null)
                return BadRequest(new McpOAuthModels.OAuthErrorResponse(error, errorDesc));

            return Ok(response);
        }

        return BadRequest(new McpOAuthModels.OAuthErrorResponse(
            "unsupported_grant_type",
            $"Grant type '{request.GrantType}' is not supported. Supported: 'authorization_code', 'refresh_token'."));
    }

    [HttpPost("oauth/revoke")]
    [AllowAnonymous]
    public async Task<IActionResult> RevokeToken(
        [FromBody] McpOAuthModels.RevokeTokenRequest request,
        CancellationToken ct)
    {
        var guard = CheckEnabledAndSecret();
        if (guard is not null) return guard;

        await _oauth.RevokeTokenAsync(request.ClientId, request.ClientSecret, request.Token, request.TokenTypeHint, ct);
        return Ok();
    }
}
