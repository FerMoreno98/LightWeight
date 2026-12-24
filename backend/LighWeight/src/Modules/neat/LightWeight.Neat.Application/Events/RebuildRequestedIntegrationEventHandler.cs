using LightWeight.Neat.Domain.Repositories;
using LightWeight.shared.Contracts.Dashboard;
using LightWeight.shared.Messaging;
using LightWeight.shared.Types;

namespace LightWeight.Neat.Application.Events;

/// <summary>
/// The dashboard has emptied the projections of a user: publish again a "Recorded" event for every logged activity.
/// Read-only: it does not modify the logs nor raise domain events
/// </summary>
public sealed class RebuildRequestedIntegrationEventHandler : IIntegrationEventHandler<RebuildRequestedIntegrationEvent>
{
    private readonly IActivityLogRepository _logs;
    private readonly IEventPublisher _publisher;
    private readonly IClock _clock;

    public RebuildRequestedIntegrationEventHandler(IActivityLogRepository logs, IEventPublisher publisher, IClock clock)
    {
        _logs = logs;
        _publisher = publisher;
        _clock = clock;
    }

    public async Task HandleAsync(RebuildRequestedIntegrationEvent @event, CancellationToken ct = default)
    {
        DateTime now = _clock.UtcNow;
        foreach (var log in await _logs.GetAllOfAUserAsync(@event.UserId, ct))
            await _publisher.PublishAsync(NeatIntegrationEventMapper.ActivityRecorded(log.ToSnapshot(), now), ct);
    }
}
