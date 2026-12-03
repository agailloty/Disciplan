using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Disciplaner.Domain.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Disciplaner.Tests;

/// <summary>
/// Verifies the security separation between the main application (Disciplaner.Web.Server)
/// and the standalone MCP server container (Disciplaner.Mcp).
/// </summary>
public class McpSeparationSecurityTests
{
    private const string InitializeRequest =
        """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-11-25","capabilities":{},"clientInfo":{"name":"sep-tests","version":"1.0"}}}""";

    private static async Task<string> CreatePatAsync(ApiFactory factory, string user, string scopes)
    {
        using var api = factory.ClientFor(user);
        using var created = await api.PostAsJsonAsync("/api/me/mcp-tokens", new { name = "sep-test", scopes });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var doc = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task Main_application_does_not_expose_mcp_or_oauth_endpoints()
    {
        using var backend = new ApiFactory();
        await backend.SeedAsync();

        using var client = backend.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

        using var mcpPost = await client.PostAsync("/mcp",
            new StringContent(InitializeRequest, Encoding.UTF8, "application/json"));
        Assert.True(
            mcpPost.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed,
            $"Expected 404/405 for POST /mcp on main app, got {mcpPost.StatusCode}");

        using var oauthRegister = await client.PostAsJsonAsync("/oauth/register",
            new { client_name = "test", redirect_uris = new[] { "http://localhost/cb" } });
        Assert.True(
            oauthRegister.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed,
            $"Expected 404/405 for POST /oauth/register on main app, got {oauthRegister.StatusCode}");

        using var oauthToken = await client.PostAsync("/oauth/token",
            new StringContent("grant_type=authorization_code", Encoding.UTF8, "application/x-www-form-urlencoded"));
        Assert.True(
            oauthToken.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed,
            $"Expected 404/405 for POST /oauth/token on main app, got {oauthToken.StatusCode}");
    }

    [Fact]
    public async Task Standalone_mcp_server_exposes_health_endpoint()
    {
        using var backend = new ApiFactory();
        await backend.SeedAsync();
        using var mcpClient = backend.CreateMcpClient();

        using var response = await mcpClient.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Read_only_pat_cannot_perform_write_requests_directly_against_backend()
    {
        using var backend = new ApiFactory();
        await backend.SeedAsync();
        var readPat = await CreatePatAsync(backend, "member", McpTokenSecurity.ReadScope);

        using var client = backend.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", readPat);

        // Read works
        using var getProjects = await client.GetAsync("/api/projects");
        Assert.Equal(HttpStatusCode.OK, getProjects.StatusCode);

        // Write is blocked at backend middleware level
        using var createProject = await client.PostAsJsonAsync("/api/projects",
            new { name = "Blocked", key = "BLK", description = "Should fail" });
        Assert.Equal(HttpStatusCode.Forbidden, createProject.StatusCode);
    }

    [Fact]
    public async Task Mcp_pat_cannot_access_sensitive_management_or_admin_endpoints_on_backend()
    {
        using var backend = new ApiFactory();
        await backend.SeedAsync();
        var rwPat = await CreatePatAsync(backend, "member", McpTokenSecurity.ReadWriteScope);

        using var client = backend.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", rwPat);

        foreach (var path in new[]
        {
            "/api/me/mcp-tokens",
            "/api/me/oauth-authorizations",
            "/api/admin/users",
            "/api/users"
        })
        {
            using var response = await client.GetAsync(path);
            Assert.True(
                response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized,
                $"Expected 401/403 for {path} with MCP PAT, got {response.StatusCode}");
        }
    }

    [Fact]
    public async Task Backend_internal_secret_blocks_unauthenticated_mcp_server_and_allows_matching_secret()
    {
        const string secret = "super-secret-shared-between-mcp-and-backend";

        using var backend = new ApiFactory();
        using var securedBackend = backend.WithWebHostBuilder(b => b.UseSetting("Mcp:InternalSecret", secret));
        await backend.SeedAsync();
        var pat = await CreatePatAsync(backend, "member", McpTokenSecurity.ReadScope);

        // Direct call to /api/mcp/whoami without secret header fails
        using var direct = securedBackend.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        direct.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pat);
        using var rejected = await direct.GetAsync("/api/mcp/whoami");
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);

        // Standalone MCP server configured with the matching secret succeeds
        using var mcpFactory = new McpFactory(backend, b =>
        {
            b.UseSetting("Mcp:InternalSecret", secret);
            b.ConfigureServices(services =>
            {
                services.AddHttpClient(Disciplaner.Mcp.Backend.BackendApiClient.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => securedBackend.Server.CreateHandler());
            });
        });
        using var mcpClient = mcpFactory.CreateMcpClient(pat);
        var req = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent(InitializeRequest, Encoding.UTF8, "application/json")
        };
        req.Headers.Accept.ParseAdd("application/json");
        req.Headers.Accept.ParseAdd("text/event-stream");
        using var ok = await mcpClient.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }
}
