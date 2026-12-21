using LightWeight.Auth.Domain.Aggregates;

namespace LightWeight.Auth.Domain.Repository;

public interface IOAuthClientRepository
{
    Task AddAsync(OAuthClient client, CancellationToken ct = default);
    Task<OAuthClient?> GetByClientIdAsync(string clientId, CancellationToken ct = default);
}

public interface IOAuthAuthorizationCodeRepository
{
    Task AddAsync(OAuthAuthorizationCode code, CancellationToken ct = default);
    Task<OAuthAuthorizationCode?> GetByCodeHashAsync(string codeHash, CancellationToken ct = default);
}

public interface IOAuthRefreshTokenRepository
{
    Task AddAsync(OAuthRefreshToken token, CancellationToken ct = default);
    Task<OAuthRefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);
    Task<List<OAuthRefreshToken>> GetByFamilyIdAsync(Guid familyId, CancellationToken ct = default);
    Task<List<OAuthRefreshToken>> GetByFamilyIdForUserAsync(Guid familyId, Guid userId, CancellationToken ct = default);
    Task<List<OAuthRefreshToken>> GetActiveByUserIdAsync(Guid userId, DateTime now, CancellationToken ct = default);
}
