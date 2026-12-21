using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Repository;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.Auth.Infrastructure.Persistence.Repositories;

public sealed class OAuthClientRepository : IOAuthClientRepository
{
    private readonly AuthDbContext _dbContext;

    public OAuthClientRepository(AuthDbContext dbContext)
        => _dbContext = dbContext;

    public async Task AddAsync(OAuthClient client, CancellationToken ct = default)
        => await _dbContext.OAuthClients.AddAsync(client, ct);

    public Task<OAuthClient?> GetByClientIdAsync(string clientId, CancellationToken ct = default)
        => _dbContext.OAuthClients.SingleOrDefaultAsync(c => c.ClientId == clientId, ct);
}

public sealed class OAuthAuthorizationCodeRepository : IOAuthAuthorizationCodeRepository
{
    private readonly AuthDbContext _dbContext;

    public OAuthAuthorizationCodeRepository(AuthDbContext dbContext)
        => _dbContext = dbContext;

    public async Task AddAsync(OAuthAuthorizationCode code, CancellationToken ct = default)
        => await _dbContext.OAuthAuthorizationCodes.AddAsync(code, ct);

    public Task<OAuthAuthorizationCode?> GetByCodeHashAsync(string codeHash, CancellationToken ct = default)
        => _dbContext.OAuthAuthorizationCodes.SingleOrDefaultAsync(c => c.CodeHash == codeHash, ct);
}

public sealed class OAuthRefreshTokenRepository : IOAuthRefreshTokenRepository
{
    private readonly AuthDbContext _dbContext;

    public OAuthRefreshTokenRepository(AuthDbContext dbContext)
        => _dbContext = dbContext;

    public async Task AddAsync(OAuthRefreshToken token, CancellationToken ct = default)
        => await _dbContext.OAuthRefreshTokens.AddAsync(token, ct);

    public Task<OAuthRefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
        => _dbContext.OAuthRefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public Task<List<OAuthRefreshToken>> GetByFamilyIdAsync(Guid familyId, CancellationToken ct = default)
        => _dbContext.OAuthRefreshTokens.Where(t => t.FamilyId == familyId).ToListAsync(ct);

    public Task<List<OAuthRefreshToken>> GetByFamilyIdForUserAsync(Guid familyId, Guid userId, CancellationToken ct = default)
        => _dbContext.OAuthRefreshTokens.Where(t => t.FamilyId == familyId && t.UserId == userId).ToListAsync(ct);

    public Task<List<OAuthRefreshToken>> GetActiveByUserIdAsync(Guid userId, DateTime now, CancellationToken ct = default)
        => _dbContext.OAuthRefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.RotatedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);
}
