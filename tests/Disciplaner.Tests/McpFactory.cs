using System.Net.Http.Headers;
using Disciplaner.Mcp;
using Disciplaner.Mcp.Backend;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Disciplaner.Tests;

/// <summary>
/// Isolated test host for the standalone Disciplaner.Mcp server, wired to talk to
/// an ApiFactory backend exclusively over HTTP (no shared database or services).
/// </summary>
public sealed class McpFactory : WebApplicationFactory<McpProgram>
{
    private readonly ApiFactory _backend;
    private readonly Action<IWebHostBuilder>? _configure;

    public McpFactory(ApiFactory backend, Action<IWebHostBuilder>? configure = null)
    {
        _backend = backend;
        _configure = configure;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.UseSetting("Mcp:BackendUrl", "https://localhost");

        builder.ConfigureServices(services =>
        {
            services.AddHttpClient(BackendApiClient.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => _backend.Server.CreateHandler());
        });

        _configure?.Invoke(builder);
    }

    public HttpClient CreateMcpClient(string? bearerToken = null)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        if (!string.IsNullOrEmpty(bearerToken))
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        return client;
    }
}
