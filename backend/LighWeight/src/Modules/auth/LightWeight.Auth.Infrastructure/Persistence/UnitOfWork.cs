using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.BuildingBlocks;
using LightWeight.shared.Messaging;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.Auth.Infrastructure.Persistence;

internal sealed class AuthUnitOfWork : IAuthUnitOfWork
{

    private readonly AuthDbContext _dbContext;
    private readonly IEventDispatcher   _eventDispatcher;

    public AuthUnitOfWork(AuthDbContext dbContext, IEventDispatcher eventDispatcher)
    {
        _dbContext = dbContext;
        _eventDispatcher = eventDispatcher;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        var domainEvents = _dbContext.ChangeTracker
            .Entries<AggregateRoot<Guid>>()
            .SelectMany(e => e.Entity.DomainEvents)
            .ToList();
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(e => e.Entity is OAuthAuthorizationCode or OAuthRefreshToken))
        {
            throw new OAuthProtocolException("invalid_grant", "Authorization code or refresh token was already consumed");
        }
        // Despacha después de persistir
        await _eventDispatcher.DispatchAsync(domainEvents, cancellationToken);

        // Limpia los eventos ya despachados
        _dbContext.ChangeTracker
            .Entries<AggregateRoot<Guid>>()
            .ToList()
            .ForEach(e => e.Entity.ClearDomainEvents());
    }
}