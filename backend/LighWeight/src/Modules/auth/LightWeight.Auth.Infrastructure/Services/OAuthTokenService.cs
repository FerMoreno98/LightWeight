using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace LightWeight.Auth.Infrastructure.Services;

public sealed class OAuthTokenService : IOAuthTokenService
{
    private const int ClientIdByteLength = 16;
    private const int SecretByteLength = 32;

    private readonly IConfiguration _configuration;
    private readonly IOAuthSettings _settings;

    public OAuthTokenService(IConfiguration configuration, IOAuthSettings settings)
    {
        _configuration = configuration;
        _settings = settings;
    }

    public string GenerateClientId()
        => OAuthClient.ClientIdPrefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(ClientIdByteLength));

    public GeneratedOAuthSecret GenerateAuthorizationCode()
        => GenerateSecret(OAuthAuthorizationCode.CodePrefix);

    public GeneratedOAuthSecret GenerateRefreshToken()
        => GenerateSecret(OAuthRefreshToken.TokenPrefix);

    public string HashSecret(string plainValue)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(plainValue)));

    public bool VerifyPkceS256(string codeVerifier, string expectedCodeChallenge)
    {
        if (!OAuthAuthorizationCode.HasValidCodeVerifierFormat(codeVerifier)
            || !OAuthAuthorizationCode.HasValidCodeChallengeFormat(expectedCodeChallenge))
        {
            return false;
        }

        byte[] digest = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        string computed = Base64Url.EncodeToString(digest);
        byte[] computedBytes = Encoding.ASCII.GetBytes(computed);
        byte[] expectedBytes = Encoding.ASCII.GetBytes(expectedCodeChallenge);

        return computedBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(computedBytes, expectedBytes);
    }

    public string CreateMcpAccessToken(Guid userId, string clientId, IReadOnlyCollection<string> scopes, string resource, DateTime now)
    {
        string jwtSecret = _configuration["Jwt:Secret"]
            ?? throw new InvalidOperationException("Jwt:Secret is not configured");

        SymmetricSecurityKey key = OAuthOptions.DeriveMcpSigningKey(jwtSecret);
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString()),
            new("client_id", clientId),
            new("token_use", OAuthOptions.McpTokenUse)
        };
        foreach (string scope in scopes)
            claims.Add(new Claim("scope", scope));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _settings.Issuer,
            Audience = resource,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddSeconds(_settings.AccessTokenLifetimeSeconds),
            SigningCredentials = credentials
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private GeneratedOAuthSecret GenerateSecret(string prefix)
    {
        string plain = prefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretByteLength));
        return new GeneratedOAuthSecret(plain, HashSecret(plain));
    }
}
