namespace Disciplaner.Mcp;

/// <summary>Bound to the "Mcp" configuration section.</summary>
public sealed class McpOptions
{
    public const string SectionName = "Mcp";

    /// <summary>When false, the /mcp and OAuth endpoints return 404.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Base URL of the Disciplaner backend API (e.g. http://disciplaner:8080 or https://disciplan.example.com).
    /// Also configurable via DISCIPLAN_BACKEND_URL.
    /// </summary>
    public string BackendUrl { get; set; } = string.Empty;

    /// <summary>
    /// Optional public base URL of the Disciplaner web UI used for ticket deep links
    /// returned by MCP tools (e.g. https://disciplan.example.com). Defaults to BackendUrl
    /// or the incoming request origin. Also configurable via DISCIPLAN_PUBLIC_URL.
    /// </summary>
    public string? FrontendBaseUrl { get; set; }

    /// <summary>
    /// Optional shared secret sent in the X-Mcp-Internal-Secret header when calling
    /// backend /api/mcp/* endpoints. Also configurable via MCP_INTERNAL_SECRET.
    /// </summary>
    public string? InternalSecret { get; set; }

    /// <summary>Maximum number of tickets accepted in a single create_tickets call.</summary>
    public int MaxBatchTickets { get; set; } = 50;

    /// <summary>Maximum MCP requests per token per minute.</summary>
    public int RateLimitPerMinute { get; set; } = 60;

    /// <summary>
    /// URI of the personal access token documentation, served in the RFC 9728 metadata
    /// document. Override to point at your own hosted docs.
    /// </summary>
    public string PatDocumentationUrl { get; set; } =
        "https://github.com/agailloty/Disciplan/blob/master/docs/mcp-connector/02-guide-utilisateur.md";

    /// <summary>
    /// Public base URL of this MCP server (e.g. https://mcp.example.com) used to build
    /// the RFC 9728/8414 metadata documents and the WWW-Authenticate challenge.
    /// Also configurable via MCP_PUBLIC_BASE_URL.
    /// </summary>
    public string? PublicBaseUrl { get; set; }
}
