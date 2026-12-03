using System.Security.Claims;
using System.Threading.RateLimiting;
using Disciplaner.Application.Interfaces;
using Disciplaner.Mcp.Backend;
using Disciplaner.Mcp.McpAuth;
using Disciplaner.Mcp.OAuth;
using Disciplaner.Mcp.Resolution;
using Disciplaner.Mcp.Tools;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace Disciplaner.Mcp;

public static class DependencyInjection
{
    /// <summary>Rate-limiting policy applied to the /mcp endpoint.</summary>
    public const string RateLimitPolicy = "mcp";

    public static IServiceCollection AddDisciplanerMcp(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<McpOptions>()
            .Bind(configuration.GetSection(McpOptions.SectionName))
            .PostConfigure(options =>
            {
                // Support convenient flat environment variables alongside Mcp__*
                if (string.IsNullOrWhiteSpace(options.BackendUrl))
                    options.BackendUrl = Environment.GetEnvironmentVariable("DISCIPLAN_BACKEND_URL") ?? string.Empty;
                if (string.IsNullOrWhiteSpace(options.PublicBaseUrl))
                    options.PublicBaseUrl = Environment.GetEnvironmentVariable("MCP_PUBLIC_BASE_URL");
                if (string.IsNullOrWhiteSpace(options.FrontendBaseUrl))
                    options.FrontendBaseUrl = Environment.GetEnvironmentVariable("DISCIPLAN_PUBLIC_URL");
                if (string.IsNullOrWhiteSpace(options.InternalSecret))
                    options.InternalSecret = Environment.GetEnvironmentVariable("MCP_INTERNAL_SECRET");
            })
            .ValidateDataAnnotations()
            .Validate(o => o.MaxBatchTickets > 0, "Mcp:MaxBatchTickets must be positive.")
            .Validate(o => o.RateLimitPerMinute > 0, "Mcp:RateLimitPerMinute must be positive.")
            .Validate(o => !o.Enabled || Uri.TryCreate(o.BackendUrl, UriKind.Absolute, out _),
                "Mcp:BackendUrl (or DISCIPLAN_BACKEND_URL) must be a valid absolute URL pointing to the Disciplaner backend.");

        // HTTP client talking to the Disciplaner backend API
        services.AddHttpClient(BackendApiClient.HttpClientName, (sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<McpOptions>>().Value;
            if (Uri.TryCreate(opts.BackendUrl, UriKind.Absolute, out var baseUri))
            {
                var normalized = opts.BackendUrl.TrimEnd('/') + "/";
                client.BaseAddress = new Uri(normalized);
            }
        });

        services.AddScoped<BackendApiClient>();
        services.AddScoped<IProjectService, HttpProjectService>();
        services.AddScoped<IProjectMemberService, HttpProjectMemberService>();
        services.AddScoped<ILabelService, HttpLabelService>();
        services.AddScoped<ISprintService, HttpSprintService>();
        services.AddScoped<ITicketService, HttpTicketService>();
        services.AddScoped<ICommentService, HttpCommentService>();

        // MCP authentication (delegates verification of PATs & OAuth 2.1 tokens to backend /api/mcp/whoami)
        services.AddAuthentication(McpTokenDefaults.AuthenticationScheme)
            .AddScheme<McpTokenAuthenticationOptions, McpTokenAuthenticationHandler>(
                McpTokenDefaults.AuthenticationScheme, _ => { });
        services.AddAuthorization();

        // Tool plumbing
        services.AddHttpContextAccessor();
        services.AddScoped<McpToolContext>();
        services.AddScoped<McpReferenceResolver>();
        services.AddScoped<TerminalStatusResolver>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(RateLimitPolicy, context =>
            {
                var key = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
                return RateLimitPartition.GetFixedWindowLimiter(key, _ =>
                    new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = context.RequestServices
                            .GetRequiredService<IOptions<McpOptions>>().Value.RateLimitPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    });
            });
        });

        services.AddMcpServer(options =>
        {
            options.ServerInstructions =
                "Disciplaner is a self-hosted project management tool (projects, tickets, sprints). " +
                "Tickets are referenced as KEY-number, e.g. DISC-42, where KEY is the short project key. " +
                "All dates are ISO 8601 UTC.";
            // A 'read' token only lists the tools it can call.
            options.Filters.Request.ListToolsFilters.Add(McpScopeToolFilter.HideWriteToolsFromReadOnlyTokens);
        })
        .WithHttpTransport(options => options.Stateless = true)
        .WithToolsFromAssembly(typeof(DependencyInjection).Assembly)
        .WithPromptsFromAssembly(typeof(DependencyInjection).Assembly);

        return services;
    }

    /// <summary>
    /// Maps the MCP Streamable HTTP endpoint, authenticated with an OAuth 2.1 access token or Disciplaner PAT,
    /// alongside the OAuth 2.1 authorization server endpoints (RFC 6749, RFC 7591, RFC 7636, RFC 8414, RFC 9728).
    /// Returns null (and maps explicit 404s) when Mcp:Enabled is false.
    /// </summary>
    public static IEndpointConventionBuilder? MapDisciplanerMcp(this IEndpointRouteBuilder app, string pattern = "/mcp")
    {
        var options = app.ServiceProvider.GetRequiredService<IOptions<McpOptions>>().Value;
        if (!options.Enabled)
        {
            app.Map(pattern, () => Results.NotFound());
            app.Map(ProtectedResource.Path, () => Results.NotFound());
            app.Map(McpOAuthEndpoints.AuthorizationServerPath, () => Results.NotFound());
            app.Map(McpOAuthEndpoints.OpenIdConfigurationPath, () => Results.NotFound());
            app.Map(McpOAuthEndpoints.RegisterPath, () => Results.NotFound());
            app.Map(McpOAuthEndpoints.AuthorizePath, () => Results.NotFound());
            app.Map(McpOAuthEndpoints.TokenPath, () => Results.NotFound());
            app.Map(McpOAuthEndpoints.RevokePath, () => Results.NotFound());
            return null;
        }

        app.MapMcpOAuth();

        return app.MapMcp(pattern)
            .RequireRateLimiting(RateLimitPolicy)
            .RequireAuthorization(policy => policy
                .AddAuthenticationSchemes(McpTokenDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser());
    }
}
