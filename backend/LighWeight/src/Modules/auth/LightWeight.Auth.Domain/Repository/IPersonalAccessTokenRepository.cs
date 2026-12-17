using LightWeight.Auth.Domain.Aggregates;

namespace LightWeight.Auth.Domain.Repository;

public interface IPersonalAccessTokenRepository
{
    Task AddAsync(PersonalAccessToken token, CancellationToken ct = default);
    Task<PersonalAccessToken?> GetByIdAsync(Guid id, Guid userId, CancellationToken ct = default);
    Task<PersonalAccessToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);
    Task<List<PersonalAccessToken>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<int> CountActiveByUserIdAsync(Guid userId, DateTime now, CancellationToken ct = default);
}
