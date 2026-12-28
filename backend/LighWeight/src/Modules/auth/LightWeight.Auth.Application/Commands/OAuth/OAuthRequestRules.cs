using System.Text;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;

namespace LightWeight.Auth.Application.Commands.OAuth;

/// <summary>Shared OAuth 2.1 request validation and URI helpers used by authorization and token handlers</summary>
internal static class OAuthRequestRules
{
    /// <summary>
    /// Scopes the client asks for. Without any it gets only reading, and reading always comes along with writing
    /// because the MCP endpoint requires it
    /// </summary>
    public static string[] ParseAndValidateScopes(string? rawScope)
    {
        if (string.IsNullOrWhiteSpace(rawScope))
            return [McpScopes.Read];

        string[] scopes = rawScope.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (scopes.Length == 0 || scopes.Any(s => !McpScopes.IsSupported(s)))
            throw new OAuthProtocolException("invalid_scope", $"Supported scopes: {string.Join(", ", McpScopes.All)}");

        return scopes.Append(McpScopes.Read).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    }

    public static string ValidateAndNormalizeResource(string? rawResource, string expectedMcpResourceUri)
    {
        string canonicalExpected = TrimTrailingSlash(expectedMcpResourceUri);
        if (string.IsNullOrWhiteSpace(rawResource))
            return canonicalExpected;

        string candidate = TrimTrailingSlash(rawResource.Trim());
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? candidateUri)
            || !Uri.TryCreate(canonicalExpected, UriKind.Absolute, out Uri? expectedUri))
        {
            throw new OAuthProtocolException("invalid_target", "The requested resource URI is not valid");
        }

        bool matches = string.Equals(candidateUri.Scheme, expectedUri.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(candidateUri.Host, expectedUri.Host, StringComparison.OrdinalIgnoreCase)
            && candidateUri.Port == expectedUri.Port
            && string.Equals(TrimTrailingSlash(candidateUri.AbsolutePath), TrimTrailingSlash(expectedUri.AbsolutePath), StringComparison.Ordinal)
            && string.IsNullOrEmpty(candidateUri.Query)
            && string.IsNullOrEmpty(candidateUri.Fragment);

        if (!matches)
            throw new OAuthProtocolException("invalid_target", "The requested resource does not match this MCP server");

        return canonicalExpected;
    }

    public static void ValidateAuthorizationParameters(string? responseType, string? codeChallenge, string? codeChallengeMethod)
    {
        if (!string.Equals(responseType, "code", StringComparison.Ordinal))
            throw new OAuthProtocolException("unsupported_response_type", "Only response_type=code is supported");

        if (!string.Equals(codeChallengeMethod, OAuthAuthorizationCode.RequiredCodeChallengeMethod, StringComparison.Ordinal))
            throw new OAuthProtocolException("invalid_request", "PKCE code_challenge_method must be S256");

        if (!OAuthAuthorizationCode.HasValidCodeChallengeFormat(codeChallenge))
            throw new OAuthProtocolException("invalid_request", "PKCE code_challenge is missing or malformed");
    }

    public static string BuildCallbackUrl(string redirectUri, IReadOnlyList<(string Key, string? Value)> queryParams)
    {
        var sb = new StringBuilder(redirectUri);
        bool hasQuery = redirectUri.Contains('?', StringComparison.Ordinal);

        foreach (var (key, value) in queryParams)
        {
            if (string.IsNullOrEmpty(value))
                continue;
            sb.Append(hasQuery ? '&' : '?');
            hasQuery = true;
            sb.Append(Uri.EscapeDataString(key));
            sb.Append('=');
            sb.Append(Uri.EscapeDataString(value));
        }

        return sb.ToString();
    }

    private static string TrimTrailingSlash(string value)
        => value.Length > 1 ? value.TrimEnd('/') : value;
}
