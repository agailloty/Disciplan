using System.Text;
using Disciplaner.Application.Mcp;
using Disciplaner.Domain.Common;
using Disciplaner.Mcp.Backend;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace Disciplaner.Mcp.OAuth;

public static class McpOAuthEndpoints
{
    public const string ProtectedResourcePath = "/.well-known/oauth-protected-resource";
    public const string AuthorizationServerPath = "/.well-known/oauth-authorization-server";
    public const string OpenIdConfigurationPath = "/.well-known/openid-configuration";
    public const string RegisterPath = "/oauth/register";
    public const string AuthorizePath = "/oauth/authorize";
    public const string TokenPath = "/oauth/token";
    public const string RevokePath = "/oauth/revoke";

    public static IEndpointRouteBuilder MapMcpOAuth(this IEndpointRouteBuilder app)
    {
        // ── 1. RFC 9728 Protected Resource Metadata ─────────────────────────────
        app.MapGet(ProtectedResourcePath, (HttpRequest request, IOptions<McpOptions> options) =>
        {
            var baseUrl = GetBaseUrl(request, options.Value);
            var metadata = new McpOAuthModels.ProtectedResourceMetadata(
                Resource: baseUrl,
                AuthorizationServers: [baseUrl],
                ScopesSupported: [McpTokenSecurity.ReadScope, McpTokenSecurity.ReadWriteScope],
                BearerMethodsSupported: ["header"],
                Documentation: options.Value.PatDocumentationUrl,
                ResourceDocumentation: options.Value.PatDocumentationUrl);

            return Results.Ok(metadata);
        });

        // ── 2. RFC 8414 Authorization Server Metadata ───────────────────────────
        var handleServerMetadata = (HttpRequest request, IOptions<McpOptions> options) =>
        {
            var baseUrl = GetBaseUrl(request, options.Value);
            var metadata = new McpOAuthModels.AuthorizationServerMetadata(
                Issuer: baseUrl,
                AuthorizationEndpoint: $"{baseUrl}{AuthorizePath}",
                TokenEndpoint: $"{baseUrl}{TokenPath}",
                RegistrationEndpoint: $"{baseUrl}{RegisterPath}",
                RevocationEndpoint: $"{baseUrl}{RevokePath}",
                ResponseTypesSupported: ["code"],
                GrantTypesSupported: ["authorization_code", "refresh_token"],
                TokenEndpointAuthMethodsSupported: ["none", "client_secret_post", "client_secret_basic"],
                CodeChallengeMethodsSupported: [McpOAuthSecurity.PkceMethodS256],
                ScopesSupported: [McpTokenSecurity.ReadScope, McpTokenSecurity.ReadWriteScope]);

            return Results.Ok(metadata);
        };

        app.MapGet(AuthorizationServerPath, handleServerMetadata);
        app.MapGet(OpenIdConfigurationPath, handleServerMetadata);

        // ── 3. RFC 7591 Dynamic Client Registration ──────────────────────────────
        app.MapPost(RegisterPath, async (HttpRequest request, BackendApiClient backend, CancellationToken ct) =>
        {
            var body = await request.ReadFromJsonAsync<McpOAuthModels.ClientRegistrationRequest>(cancellationToken: ct);
            if (body is null)
                return Results.BadRequest(new McpOAuthModels.OAuthErrorResponse("invalid_request", "Missing request body."));

            var (response, error, _) = await backend.RegisterClientAsync(body, ct);
            if (error is not null)
                return Results.BadRequest(error);

            return Results.Json(response, statusCode: StatusCodes.Status201Created);
        });

        // ── 4. RFC 6749 Authorization Endpoint (GET) ─────────────────────────────
        app.MapGet(AuthorizePath, async (
            HttpRequest request,
            BackendApiClient backend,
            CancellationToken ct) =>
        {
            var clientId = request.Query["client_id"].ToString();
            var redirectUri = request.Query["redirect_uri"].ToString();
            var responseType = request.Query["response_type"].ToString();
            var codeChallenge = request.Query["code_challenge"].ToString();
            var codeChallengeMethod = request.Query["code_challenge_method"].ToString();
            var scope = request.Query["scope"].ToString();
            var state = request.Query["state"].ToString();

            var validation = await backend.ValidateAuthorizeAsync(
                new McpOAuthModels.AuthorizeValidateRequest(
                    clientId, redirectUri, responseType, codeChallenge, codeChallengeMethod, scope),
                ct);

            if (!validation.Valid)
            {
                if (validation.CanRedirectOnError)
                {
                    var redirect = BuildRedirectUrl(redirectUri, [
                        ("error", validation.Error),
                        ("error_description", validation.ErrorDescription ?? validation.Error),
                        ("state", state)
                    ]);
                    return Results.Redirect(redirect);
                }

                return Results.BadRequest(new McpOAuthModels.OAuthErrorResponse(
                    validation.Error ?? "invalid_request", validation.ErrorDescription));
            }

            var html = McpOAuthConsentPage.Render(
                clientName: validation.ClientName!,
                scope: validation.NormalizedScope!,
                redirectUri: redirectUri,
                state: state,
                clientId: validation.ClientId!,
                codeChallenge: codeChallenge,
                codeChallengeMethod: string.IsNullOrWhiteSpace(codeChallengeMethod) ? "S256" : codeChallengeMethod,
                currentUserEmail: null);

            return Results.Content(html, "text/html; charset=utf-8", Encoding.UTF8);
        });

        // ── 5. RFC 6749 Authorization Endpoint (POST) ────────────────────────────
        app.MapPost(AuthorizePath, async (
            HttpRequest request,
            BackendApiClient backend,
            CancellationToken ct) =>
        {
            var form = await request.ReadFormAsync(ct);
            var clientId = form["client_id"].ToString();
            var redirectUri = form["redirect_uri"].ToString();
            var scope = form["scope"].ToString();
            var state = form["state"].ToString();
            var codeChallenge = form["code_challenge"].ToString();
            var codeChallengeMethod = form["code_challenge_method"].ToString();
            var action = form["action"].ToString();
            var email = form["email"].ToString();
            var password = form["password"].ToString();

            if (string.Equals(action, "deny", StringComparison.OrdinalIgnoreCase))
            {
                var validation = await backend.ValidateAuthorizeAsync(
                    new McpOAuthModels.AuthorizeValidateRequest(
                        clientId, redirectUri, "code", codeChallenge, codeChallengeMethod, scope),
                    ct);

                if (!validation.Valid)
                {
                    if (validation.CanRedirectOnError)
                    {
                        return Results.Redirect(BuildRedirectUrl(redirectUri, [
                            ("error", validation.Error),
                            ("error_description", validation.ErrorDescription ?? validation.Error),
                            ("state", state)
                        ]));
                    }
                    return Results.BadRequest(new McpOAuthModels.OAuthErrorResponse(
                        validation.Error ?? "invalid_request", validation.ErrorDescription));
                }

                return Results.Redirect(BuildRedirectUrl(redirectUri, [
                    ("error", "access_denied"),
                    ("error_description", "The user denied the authorization request."),
                    ("state", state)
                ]));
            }

            var approval = await backend.ApproveAuthorizeAsync(
                new McpOAuthModels.AuthorizeApproveRequest(
                    clientId, redirectUri, scope, codeChallenge, codeChallengeMethod, email, password),
                ct);

            if (!approval.Approved)
            {
                if (approval.InvalidCredentials)
                {
                    var html = McpOAuthConsentPage.Render(
                        clientName: approval.ClientName!,
                        scope: approval.NormalizedScope!,
                        redirectUri: redirectUri,
                        state: state,
                        clientId: approval.ClientId!,
                        codeChallenge: codeChallenge,
                        codeChallengeMethod: codeChallengeMethod,
                        errorMessage: approval.ErrorDescription ?? "Identifiants invalides ou compte inactif.");
                    return Results.Content(html, "text/html; charset=utf-8", Encoding.UTF8);
                }

                if (approval.CanRedirectOnError)
                {
                    return Results.Redirect(BuildRedirectUrl(redirectUri, [
                        ("error", approval.Error),
                        ("error_description", approval.ErrorDescription ?? approval.Error),
                        ("state", state)
                    ]));
                }

                return Results.BadRequest(new McpOAuthModels.OAuthErrorResponse(
                    approval.Error ?? "invalid_request", approval.ErrorDescription));
            }

            return Results.Redirect(BuildRedirectUrl(redirectUri, [
                ("code", approval.Code),
                ("state", state)
            ]));
        });

        // ── 6. RFC 6749 Token Endpoint (POST) ────────────────────────────────────
        app.MapPost(TokenPath, async (HttpRequest request, BackendApiClient backend, CancellationToken ct) =>
        {
            string? grantType = null;
            string? clientId = null;
            string? clientSecret = null;
            string? code = null;
            string? redirectUri = null;
            string? codeVerifier = null;
            string? refreshToken = null;
            string? scope = null;

            var authHeader = request.Headers.Authorization.ToString();
            if (authHeader.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var creds = Encoding.UTF8.GetString(Convert.FromBase64String(authHeader["Basic ".Length..].Trim())).Split(':', 2);
                    if (creds.Length == 2)
                    {
                        clientId = creds[0];
                        clientSecret = creds[1];
                    }
                }
                catch
                {
                    return Results.BadRequest(new McpOAuthModels.OAuthErrorResponse("invalid_client", "Malformed Basic credentials."));
                }
            }

            if (request.HasFormContentType)
            {
                var form = await request.ReadFormAsync(ct);
                grantType = form["grant_type"].ToString();
                clientId ??= form["client_id"].ToString();
                clientSecret ??= form["client_secret"].ToString();
                code = form["code"].ToString();
                redirectUri = form["redirect_uri"].ToString();
                codeVerifier = form["code_verifier"].ToString();
                refreshToken = form["refresh_token"].ToString();
                scope = form["scope"].ToString();
            }
            else
            {
                try
                {
                    using var doc = await System.Text.Json.JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("grant_type", out var g)) grantType = g.GetString();
                    if (root.TryGetProperty("client_id", out var c)) clientId ??= c.GetString();
                    if (root.TryGetProperty("client_secret", out var s)) clientSecret ??= s.GetString();
                    if (root.TryGetProperty("code", out var cd)) code = cd.GetString();
                    if (root.TryGetProperty("redirect_uri", out var ru)) redirectUri = ru.GetString();
                    if (root.TryGetProperty("code_verifier", out var cv)) codeVerifier = cv.GetString();
                    if (root.TryGetProperty("refresh_token", out var rt)) refreshToken = rt.GetString();
                    if (root.TryGetProperty("scope", out var sc)) scope = sc.GetString();
                }
                catch
                {
                    return Results.BadRequest(new McpOAuthModels.OAuthErrorResponse("invalid_request", "Unable to parse request body."));
                }
            }

            var (response, error, _) = await backend.ExchangeTokenAsync(
                new McpOAuthModels.TokenExchangeRequest(
                    grantType, clientId, clientSecret, code, redirectUri, codeVerifier, refreshToken, scope),
                ct);

            if (error is not null)
                return Results.BadRequest(error);

            return Results.Ok(response);
        });

        // ── 7. RFC 7009 Token Revocation Endpoint (POST) ─────────────────────────
        app.MapPost(RevokePath, async (HttpRequest request, BackendApiClient backend, CancellationToken ct) =>
        {
            string? token = null;
            string? tokenTypeHint = null;
            string? clientId = null;
            string? clientSecret = null;

            var authHeader = request.Headers.Authorization.ToString();
            if (authHeader.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var creds = Encoding.UTF8.GetString(Convert.FromBase64String(authHeader["Basic ".Length..].Trim())).Split(':', 2);
                    if (creds.Length == 2)
                    {
                        clientId = creds[0];
                        clientSecret = creds[1];
                    }
                }
                catch { }
            }

            if (request.HasFormContentType)
            {
                var form = await request.ReadFormAsync(ct);
                token = form["token"].ToString();
                tokenTypeHint = form["token_type_hint"].ToString();
                clientId ??= form["client_id"].ToString();
                clientSecret ??= form["client_secret"].ToString();
            }
            else
            {
                try
                {
                    using var doc = await System.Text.Json.JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("token", out var t)) token = t.GetString();
                    if (root.TryGetProperty("token_type_hint", out var th)) tokenTypeHint = th.GetString();
                    if (root.TryGetProperty("client_id", out var c)) clientId ??= c.GetString();
                    if (root.TryGetProperty("client_secret", out var s)) clientSecret ??= s.GetString();
                }
                catch { }
            }

            await backend.RevokeTokenAsync(
                new McpOAuthModels.RevokeTokenRequest(clientId, clientSecret, token, tokenTypeHint),
                ct);
            return Results.Ok();
        });

        return app;
    }

    /// <summary>
    /// Absolute base URL advertised in the OAuth discovery documents. Uses
    /// McpOptions.PublicBaseUrl when configured, otherwise falls back to the
    /// request scheme and host (correct behind a proxy forwarding X-Forwarded-Proto).
    /// </summary>
    public static string GetBaseUrl(HttpRequest request, McpOptions options) =>
        string.IsNullOrWhiteSpace(options.PublicBaseUrl)
            ? $"{request.Scheme}://{request.Host}"
            : options.PublicBaseUrl.TrimEnd('/');

    private static string BuildRedirectUrl(string redirectUri, IEnumerable<(string Key, string? Value)> queryParams)
    {
        var sb = new StringBuilder(redirectUri);
        var hasQuery = redirectUri.Contains('?');

        foreach (var (key, value) in queryParams)
        {
            if (string.IsNullOrEmpty(value))
                continue;

            sb.Append(hasQuery ? '&' : '?');
            hasQuery = true;
            sb.Append(Uri.EscapeDataString(key));
            sb.Append('=');
            sb.Append(Uri.EscapeDataString(value));
        }

        return sb.ToString();
    }
}
