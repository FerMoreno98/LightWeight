namespace LightWeight.Auth.Domain.Services;

public sealed record GeneratedPersonalAccessToken(string PlainToken, string TokenPrefix, string TokenHash);

/// <summary>Generates high-entropy personal access tokens and computes their deterministic SHA-256 hash</summary>
public interface IPersonalAccessTokenGenerator
{
    GeneratedPersonalAccessToken Generate();
    string Hash(string plainToken);
}
