using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Repository;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.Auth.Infrastructure.Persistence.Repositories;

public sealed class PersonalAccessTokenRepository : IPersonalAccessTokenRepository
{
    private readonly AuthDbContext _dbContext;

    public PersonalAccessTokenRepository(AuthDbContext dbContext)
        => _dbContext = dbContext;

    public async Task AddAsync(PersonalAccessToken token, CancellationToken ct = default)
        => await _dbContext.PersonalAccessTokens.AddAsync(token, ct);

    public Task<PersonalAccessToken?> GetByIdAsync(Guid id, Guid userId, CancellationToken ct = default)
        => _dbContext.PersonalAccessTokens.SingleOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct);

    public Task<PersonalAccessToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default)
        => _dbContext.PersonalAccessTokens.SingleOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public Task<List<PersonalAccessToken>> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
        => _dbContext.PersonalAccessTokens
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

    public Task<int> CountActiveByUserIdAsync(Guid userId, DateTime now, CancellationToken ct = default)
        => _dbContext.PersonalAccessTokens
            .CountAsync(t => t.UserId == userId && t.RevokedAt == null && (t.ExpiresAt == null || t.ExpiresAt > now), ct);
}
