namespace LightWeight.Auth.Domain.Services;

public sealed record GeneratedOAuthSecret(string PlainValue, string Hash);

/// <summary>Cryptographic primitives for OAuth 2.1 (client IDs, codes, refresh tokens, PKCE S256, and MCP JWTs)</summary>
public interface IOAuthTokenService
{
    string GenerateClientId();
    GeneratedOAuthSecret GenerateAuthorizationCode();
    GeneratedOAuthSecret GenerateRefreshToken();
    string HashSecret(string plainValue);
    bool VerifyPkceS256(string codeVerifier, string expectedCodeChallenge);
    string CreateMcpAccessToken(Guid userId, string clientId, IReadOnlyCollection<string> scopes, string resource, DateTime now);
}

/// <summary>Public OAuth 2.1 URLs and token lifetime exposed to Application without depending on IConfiguration</summary>
public interface IOAuthSettings
{
    /// <summary>Canonical issuer URL without trailing slash (e.g. "https://lightweight.example.com")</summary>
    string Issuer { get; }
    /// <summary>Canonical MCP protected resource URI (e.g. "https://lightweight.example.com/api/mcp")</summary>
    string McpResourceUri { get; }
    /// <summary>Public frontend base URL without trailing slash (same as Issuer in production)</summary>
    string FrontendBaseUrl { get; }
    /// <summary>Access token lifetime in seconds (default 3600 = 1 hour)</summary>
    int AccessTokenLifetimeSeconds { get; }
}
