using LightWeight.Auth.Domain.Exceptions;
using LightWeight.shared.BuildingBlocks;

namespace LightWeight.Auth.Domain.Aggregates;

/// <summary>
/// Public OAuth 2.1 client registered dynamically via RFC 7591 (such as Claude.ai, ChatGPT or MCP Inspector).
/// Only public PKCE clients (no client secret) with strictly validated HTTPS or loopback redirect URIs are allowed.
/// </summary>
public sealed class OAuthClient : AggregateRoot<Guid>
{
    public const string ClientIdPrefix = "lw_cli_";
    public const int MaxClientNameLength = 100;
    public const int MaxRedirectUris = 5;
    public const int MaxRedirectUriLength = 512;

    private List<string> _redirectUris = [];

    // EF Core materialization constructor
    private OAuthClient() : base(Guid.Empty)
    {
        ClientId = string.Empty;
        ClientName = string.Empty;
    }

    private OAuthClient(Guid id, string clientId, string clientName, List<string> redirectUris, DateTime createdAt)
        : base(id)
    {
        ClientId = clientId;
        ClientName = clientName;
        _redirectUris = redirectUris;
        CreatedAt = createdAt;
    }

    public string ClientId { get; private set; }
    public string ClientName { get; private set; }
    public IReadOnlyList<string> RedirectUris => _redirectUris.AsReadOnly();
    public DateTime CreatedAt { get; private set; }

    public static OAuthClient Register
    (
        string clientId,
        string clientName,
        IReadOnlyCollection<string> redirectUris,
        DateTime now
    )
    {
        if (string.IsNullOrWhiteSpace(clientId))
            throw new OAuthProtocolException("invalid_client_metadata", "Client ID is required");

        string trimmedName = clientName?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmedName) || trimmedName.Length > MaxClientNameLength)
            throw new OAuthProtocolException("invalid_client_metadata", $"Client name is required and must be at most {MaxClientNameLength} characters");

        if (redirectUris is null || redirectUris.Count == 0 || redirectUris.Count > MaxRedirectUris)
            throw new OAuthProtocolException("invalid_redirect_uri", $"Between 1 and {MaxRedirectUris} redirect URIs are required");

        var normalized = new List<string>(redirectUris.Count);
        foreach (string raw in redirectUris)
        {
            string uri = raw?.Trim() ?? string.Empty;
            if (!IsAllowedRedirectUri(uri))
                throw new OAuthProtocolException("invalid_redirect_uri", $"Redirect URI '{uri}' is not allowed");

            if (!normalized.Contains(uri, StringComparer.Ordinal))
                normalized.Add(uri);
        }

        return new OAuthClient(Guid.CreateVersion7(), clientId, trimmedName, normalized, now);
    }

    /// <summary>Exact byte-for-byte redirect_uri match per OAuth 2.1 §2.3.1</summary>
    public bool IsRedirectUriRegistered(string redirectUri)
        => !string.IsNullOrEmpty(redirectUri)
           && _redirectUris.Contains(redirectUri, StringComparer.Ordinal);

    /// <summary>
    /// Allows absolute HTTPS URIs or local loopback HTTP URIs (localhost / 127.0.0.1 / [::1]) per OAuth 2.1 §1.5 & RFC 8252.
    /// Rejects fragments (#), embedded credentials (user:pass@), and non-loopback plain HTTP.
    /// </summary>
    public static bool IsAllowedRedirectUri(string? rawUri)
    {
        if (string.IsNullOrWhiteSpace(rawUri) || rawUri.Length > MaxRedirectUriLength)
            return false;

        if (rawUri.Contains('#', StringComparison.Ordinal))
            return false;

        if (!Uri.TryCreate(rawUri, UriKind.Absolute, out Uri? uri))
            return false;

        if (!string.IsNullOrEmpty(uri.UserInfo) || string.IsNullOrWhiteSpace(uri.Host))
            return false;

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return true;

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(uri.Host, "127.0.0.1", StringComparison.Ordinal)
                || string.Equals(uri.Host, "[::1]", StringComparison.Ordinal)
                || string.Equals(uri.Host, "::1", StringComparison.Ordinal);
        }

        return false;
    }
}
