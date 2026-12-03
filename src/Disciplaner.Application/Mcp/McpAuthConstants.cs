namespace Disciplaner.Application.Mcp;

public static class McpAuthConstants
{
    public const string AuthenticationScheme = "DisciplanerMcpToken";

    /// <summary>Claim carrying the token scopes ("read" or "read+write") for tool-level checks.</summary>
    public const string ScopesClaimType = "mcp_scopes";

    /// <summary>Claim carrying the token display name, for logging and audit.</summary>
    public const string TokenNameClaimType = "mcp_token_name";

    /// <summary>Optional header used to authenticate the standalone MCP server to backend /api/mcp/* endpoints.</summary>
    public const string InternalSecretHeaderName = "X-Mcp-Internal-Secret";
}
