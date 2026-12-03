using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Disciplaner.Application.Exceptions;
using Disciplaner.Application.Mcp;
using Disciplaner.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using ModelContextProtocol;

namespace Disciplaner.Mcp.Backend;

/// <summary>
/// HTTP client used by the standalone MCP server to communicate with the Disciplaner backend.
/// User-scoped calls forward the caller's Bearer token (PAT or OAuth access token) so the
/// backend enforces identity, project roles, and token scopes.
/// </summary>
public sealed class BackendApiClient
{
    public const string HttpClientName = "DisciplanerBackend";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IOptions<McpOptions> _options;

    public BackendApiClient(
        IHttpClientFactory httpClientFactory,
        IHttpContextAccessor httpContextAccessor,
        IOptions<McpOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _httpContextAccessor = httpContextAccessor;
        _options = options;
    }

    private HttpClient CreateClient() => _httpClientFactory.CreateClient(HttpClientName);

    private void AttachInternalSecret(HttpRequestMessage request)
    {
        var secret = _options.Value.InternalSecret;
        if (!string.IsNullOrWhiteSpace(secret))
            request.Headers.TryAddWithoutValidation(McpAuthConstants.InternalSecretHeaderName, secret);
    }

    private void AttachCallerAuthorization(HttpRequestMessage request)
    {
        var auth = _httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(auth))
            request.Headers.TryAddWithoutValidation("Authorization", auth);
    }

    // ── Auth / OAuth protocol calls to backend /api/mcp/* ────────────────────

    public async Task<McpOAuthModels.McpWhoAmIResponse?> WhoAmIAsync(string rawBearerToken, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/mcp/whoami");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", rawBearerToken);
        AttachInternalSecret(request);

        using var response = await client.SendAsync(request, ct);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<McpOAuthModels.McpWhoAmIResponse>(JsonOptions, ct);
    }

    public async Task<(McpOAuthModels.ClientRegistrationResponse? Response, McpOAuthModels.OAuthErrorResponse? Error, HttpStatusCode StatusCode)> RegisterClientAsync(
        McpOAuthModels.ClientRegistrationRequest body, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/mcp/oauth/register")
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };
        AttachInternalSecret(request);

        using var response = await client.SendAsync(request, ct);
        if (response.IsSuccessStatusCode)
        {
            var payload = await response.Content.ReadFromJsonAsync<McpOAuthModels.ClientRegistrationResponse>(JsonOptions, ct);
            return (payload, null, response.StatusCode);
        }

        var error = await TryReadOAuthErrorAsync(response, ct);
        return (null, error, response.StatusCode);
    }

    public async Task<McpOAuthModels.AuthorizeValidateResponse> ValidateAuthorizeAsync(
        McpOAuthModels.AuthorizeValidateRequest body, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/mcp/oauth/authorize/validate")
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };
        AttachInternalSecret(request);

        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<McpOAuthModels.AuthorizeValidateResponse>(JsonOptions, ct))!;
    }

    public async Task<McpOAuthModels.AuthorizeApproveResponse> ApproveAuthorizeAsync(
        McpOAuthModels.AuthorizeApproveRequest body, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/mcp/oauth/authorize/approve")
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };
        AttachInternalSecret(request);

        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<McpOAuthModels.AuthorizeApproveResponse>(JsonOptions, ct))!;
    }

    public async Task<(McpOAuthModels.TokenResponse? Response, McpOAuthModels.OAuthErrorResponse? Error, HttpStatusCode StatusCode)> ExchangeTokenAsync(
        McpOAuthModels.TokenExchangeRequest body, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/mcp/oauth/token")
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };
        AttachInternalSecret(request);

        using var response = await client.SendAsync(request, ct);
        if (response.IsSuccessStatusCode)
        {
            var payload = await response.Content.ReadFromJsonAsync<McpOAuthModels.TokenResponse>(JsonOptions, ct);
            return (payload, null, response.StatusCode);
        }

        var error = await TryReadOAuthErrorAsync(response, ct);
        return (null, error, response.StatusCode);
    }

    public async Task RevokeTokenAsync(McpOAuthModels.RevokeTokenRequest body, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/mcp/oauth/revoke")
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };
        AttachInternalSecret(request);

        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }

    // ── User-scoped REST API helpers ─────────────────────────────────────────

    public async Task<T> GetRequiredAsync<T>(string path, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        AttachCallerAuthorization(request);

        using var response = await client.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct))!;
    }

    public async Task<T?> GetOrNullAsync<T>(string path, CancellationToken ct) where T : class
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        AttachCallerAuthorization(request);

        using var response = await client.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
    }

    public async Task<(T Payload, int TotalCount)> GetPagedAsync<T>(string path, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        AttachCallerAuthorization(request);

        using var response = await client.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        var payload = (await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct))!;
        var total = 0;
        if (response.Headers.TryGetValues("X-Total-Count", out var values) &&
            int.TryParse(values.FirstOrDefault(), out var parsed))
        {
            total = parsed;
        }
        return (payload, total);
    }

    public async Task<TResponse> PostAsync<TRequest, TResponse>(string path, TRequest body, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };
        AttachCallerAuthorization(request);

        using var response = await client.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, ct))!;
    }

    public async Task<TResponse> PutAsync<TRequest, TResponse>(string path, TRequest body, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Put, path)
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };
        AttachCallerAuthorization(request);

        using var response = await client.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, ct))!;
    }

    public async Task<TResponse> PutEmptyAsync<TResponse>(string path, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Put, path);
        AttachCallerAuthorization(request);

        using var response = await client.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, ct))!;
    }

    private static async Task EnsureSuccessOrThrowAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
            return;

        var message = await ReadErrorMessageAsync(response, ct);

        switch (response.StatusCode)
        {
            case HttpStatusCode.Unauthorized:
                throw new McpException("The Disciplaner backend rejected the MCP token (401 Unauthorized).");
            case HttpStatusCode.Forbidden:
                throw new ForbiddenException(string.IsNullOrWhiteSpace(message) ? "Access denied." : message);
            case HttpStatusCode.NotFound:
                throw new NotFoundException("Resource", string.IsNullOrWhiteSpace(message) ? "unknown" : message);
            case HttpStatusCode.BadRequest:
                throw new ArgumentException(string.IsNullOrWhiteSpace(message) ? "Invalid request." : message);
            default:
                throw new McpException(
                    $"Disciplaner backend returned HTTP {(int)response.StatusCode}: {message}");
        }
    }

    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var raw = await response.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(raw))
            return response.ReasonPhrase ?? string.Empty;

        var trimmed = raw.Trim();
        if (trimmed.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                var root = doc.RootElement;
                if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                {
                    var messages = new List<string>();
                    foreach (var prop in errors.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in prop.Value.EnumerateArray())
                            {
                                var text = item.GetString();
                                if (!string.IsNullOrWhiteSpace(text))
                                    messages.Add($"{prop.Name}: {text}");
                            }
                        }
                    }
                    if (messages.Count > 0)
                        return string.Join("; ", messages);
                }
                if (root.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                    return detail.GetString() ?? trimmed;
                if (root.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
                    return title.GetString() ?? trimmed;
                if (root.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                    return msg.GetString() ?? trimmed;
                if (root.TryGetProperty("error_description", out var desc) && desc.ValueKind == JsonValueKind.String)
                    return desc.GetString() ?? trimmed;
            }
            catch
            {
                // Fall back to raw text
            }
        }
        else if (trimmed.StartsWith('"') && trimmed.EndsWith('"'))
        {
            try
            {
                return JsonSerializer.Deserialize<string>(trimmed) ?? trimmed;
            }
            catch
            {
                // Fall back to raw text
            }
        }

        return trimmed;
    }

    private static async Task<McpOAuthModels.OAuthErrorResponse> TryReadOAuthErrorAsync(
        HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var err = await response.Content.ReadFromJsonAsync<McpOAuthModels.OAuthErrorResponse>(JsonOptions, ct);
            if (err is not null && !string.IsNullOrWhiteSpace(err.Error))
                return err;
        }
        catch
        {
            // Fall back
        }

        return new McpOAuthModels.OAuthErrorResponse("server_error", $"Backend returned HTTP {(int)response.StatusCode}.");
    }
}
