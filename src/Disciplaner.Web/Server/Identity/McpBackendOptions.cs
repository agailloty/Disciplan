namespace Disciplaner.Web.Server.Identity;

/// <summary>Backend-side MCP integration settings bound to the "Mcp" configuration section.</summary>
public sealed class McpBackendOptions
{
    public const string SectionName = "Mcp";

    /// <summary>
    /// When false, MCP token authentication and /api/mcp/* endpoints are disabled on the backend.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Optional shared secret required in the X-Mcp-Internal-Secret header for /api/mcp/*
    /// calls from the standalone MCP server container.
    /// </summary>
    public string? InternalSecret { get; set; }
}
