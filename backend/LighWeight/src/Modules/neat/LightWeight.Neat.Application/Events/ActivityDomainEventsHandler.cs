using LightWeight.Neat.Domain.Events;
using LightWeight.shared.Contracts.Neat;
using LightWeight.shared.Messaging;

namespace LightWeight.Neat.Application.Events;

/// <summary>Publishes the domain events of the logged activities to the rest of the modules</summary>
public sealed class ActivityDomainEventsHandler :
    IDomainEventHandler<ActivityRecordedDomainEvent>,
    IDomainEventHandler<ActivityDeletedDomainEvent>
{
    private readonly IEventPublisher _publisher;

    public ActivityDomainEventsHandler(IEventPublisher publisher) => _publisher = publisher;

    public Task HandleAsync(ActivityRecordedDomainEvent @event, CancellationToken ct = default)
        => _publisher.PublishAsync(NeatIntegrationEventMapper.ActivityRecorded(@event.Activity, @event.OccurredAtUtc), ct);

    public Task HandleAsync(ActivityDeletedDomainEvent @event, CancellationToken ct = default)
        => _publisher.PublishAsync(
            new ActivityDeletedIntegrationEvent(@event.ActivityLogId, @event.UserId, @event.Date, @event.OccurredAtUtc), ct);
}
