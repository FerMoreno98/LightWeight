using LightWeight.shared.Contracts.Training;
using LightWeight.shared.Messaging;
using LightWeight.Training.Domain.Events;

namespace LightWeight.Training.Application.Events;

/// <summary>Publishes location renames so read-side projections (like the Dashboard) update their stored label</summary>
public sealed class TrainingLocationDomainEventsHandler : IDomainEventHandler<TrainingLocationRenamedDomainEvent>
{
    private readonly IEventPublisher _publisher;

    public TrainingLocationDomainEventsHandler(IEventPublisher publisher)
    {
        _publisher = publisher;
    }

    public Task HandleAsync(TrainingLocationRenamedDomainEvent @event, CancellationToken ct = default)
        => _publisher.PublishAsync(
            new TrainingLocationRenamedIntegrationEvent(@event.LocationId, @event.UserId, @event.Name, @event.OccurredAtUtc),
            ct);
}
