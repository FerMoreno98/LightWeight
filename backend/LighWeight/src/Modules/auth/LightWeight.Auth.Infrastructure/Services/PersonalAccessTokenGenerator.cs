using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Services;

namespace LightWeight.Auth.Infrastructure.Services;

/// <summary>
/// Generates 256-bit random tokens encoded as Base64Url with the <c>lw_pat_</c> prefix and hashes them
/// deterministically with SHA-256 (uppercase hex) so incoming bearer requests can be looked up in O(1)
/// by unique index without extra server secrets
/// </summary>
public sealed class PersonalAccessTokenGenerator : IPersonalAccessTokenGenerator
{
    private const int SecretByteLength = 32;
    private const int VisiblePrefixLength = 14;

    public GeneratedPersonalAccessToken Generate()
    {
        byte[] secretBytes = RandomNumberGenerator.GetBytes(SecretByteLength);
        string plainToken = PersonalAccessToken.TokenPrefixMarker + Base64Url.EncodeToString(secretBytes);
        string prefix = plainToken[..VisiblePrefixLength];
        string hash = Hash(plainToken);
        return new GeneratedPersonalAccessToken(plainToken, prefix, hash);
    }

    public string Hash(string plainToken)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(plainToken));
        return Convert.ToHexString(hash);
    }
}
