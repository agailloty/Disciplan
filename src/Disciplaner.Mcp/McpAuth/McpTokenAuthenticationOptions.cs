using Disciplaner.Application.Mcp;
using Microsoft.AspNetCore.Authentication;

namespace Disciplaner.Mcp.McpAuth;

public static class McpTokenDefaults
{
    public const string AuthenticationScheme = McpAuthConstants.AuthenticationScheme;

    /// <summary>Claim carrying the token scopes ("read" or "read+write") for tool-level checks.</summary>
    public const string ScopesClaimType = McpAuthConstants.ScopesClaimType;

    /// <summary>Claim carrying the token display name, for logging and audit.</summary>
    public const string TokenNameClaimType = McpAuthConstants.TokenNameClaimType;
}

public sealed class McpTokenAuthenticationOptions : AuthenticationSchemeOptions
{
}
