namespace LightWeight.Auth.Domain.Exceptions;

/// <summary>
/// Domain/protocol violation with an RFC 6749 / RFC 7591 machine-readable OAuth error code
/// (e.g. "invalid_request", "invalid_grant", "invalid_client", "invalid_client_metadata").
/// </summary>
public sealed class OAuthProtocolException : AuthDomainException
{
    public string ErrorCode { get; }

    public OAuthProtocolException(string errorCode, string description) : base(description)
    {
        ErrorCode = errorCode;
    }
}
