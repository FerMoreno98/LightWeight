using System.Security.Cryptography;
using System.Text;
using LightWeight.Auth.Domain.Services;
using Microsoft.IdentityModel.Tokens;

namespace LightWeight.Auth.Infrastructure.Services;

public sealed class OAuthOptions : IOAuthSettings
{
    public const string Section = "OAuth";
    public const string McpTokenUse = "mcp_access";

    public string PublicBaseUrl { get; set; } = "http://localhost:5196";
    public string? FrontendBaseUrl { get; set; }
    public int AccessTokenLifetimeSeconds { get; set; } = 3600;

    public string Issuer => PublicBaseUrl.TrimEnd('/');
    public string McpResourceUri => $"{Issuer}/api/mcp";
    string IOAuthSettings.FrontendBaseUrl => string.IsNullOrWhiteSpace(FrontendBaseUrl)
        ? Issuer
        : FrontendBaseUrl.TrimEnd('/');

    /// <summary>
    /// Derives a dedicated 256-bit HMAC key for MCP OAuth access tokens from Jwt:Secret so web JWTs
    /// and MCP OAuth JWTs cannot be confused even at the signature level, without adding extra env vars.
    /// </summary>
    public static SymmetricSecurityKey DeriveMcpSigningKey(string jwtSecret)
    {
        if (string.IsNullOrWhiteSpace(jwtSecret))
            throw new InvalidOperationException("Jwt:Secret is not configured");

        byte[] derived = SHA256.HashData(Encoding.UTF8.GetBytes($"{jwtSecret}:mcp-oauth-v1"));
        return new SymmetricSecurityKey(derived);
    }
}
