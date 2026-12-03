using Disciplaner.Mcp.Transport.Stdio;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Disciplaner.Mcp;

public class McpProgram
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Contains("--stdio"))
            return await StdioMcpProxy.RunAsync();

        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddDisciplanerMcp(builder.Configuration);

        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });
        var useForwardedHeaders = builder.Configuration.GetValue("ForwardedHeaders:Enabled", true);

        var app = builder.Build();

        if (useForwardedHeaders)
            app.UseForwardedHeaders();

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapDisciplanerMcp("/mcp");

        await app.RunAsync();
        return 0;
    }
}
