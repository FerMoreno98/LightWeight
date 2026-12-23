using LightWeight.BodyMetrics.Domain.Events;
using LightWeight.shared.Contracts.BodyMetrics;
using LightWeight.shared.Messaging;

namespace LightWeight.BodyMetrics.Application.Events;

/// <summary>Publishes the body fat domain events to the rest of the modules</summary>
public sealed class BodyFatDomainEventsHandler :
    IDomainEventHandler<BodyFatRegisteredDomainEvent>,
    IDomainEventHandler<BodyFatCorrectedDomainEvent>,
    IDomainEventHandler<BodyFatDeletedDomainEvent>
{
    private readonly IEventPublisher _publisher;

    public BodyFatDomainEventsHandler(IEventPublisher publisher)
        => _publisher = publisher;

    public Task HandleAsync(BodyFatRegisteredDomainEvent @event, CancellationToken ct = default)
        => _publisher.PublishAsync(
            BodyMetricsIntegrationEventMapper.BodyFatRecorded(
                @event.MeasurementId,
                @event.UserId,
                @event.Percentage,
                @event.Source,
                @event.MinPercentage,
                @event.MaxPercentage,
                @event.ReliabilityScore,
                @event.Notes,
                @event.MeasuredAt,
                @event.OccurredAtUtc), ct);

    public Task HandleAsync(BodyFatCorrectedDomainEvent @event, CancellationToken ct = default)
        => _publisher.PublishAsync(
            BodyMetricsIntegrationEventMapper.BodyFatRecorded(
                @event.MeasurementId,
                @event.UserId,
                @event.Percentage,
                @event.Source,
                @event.MinPercentage,
                @event.MaxPercentage,
                @event.ReliabilityScore,
                @event.Notes,
                @event.MeasuredAt,
                @event.OccurredAtUtc), ct);

    public Task HandleAsync(BodyFatDeletedDomainEvent @event, CancellationToken ct = default)
        => _publisher.PublishAsync(
            new BodyFatDeletedIntegrationEvent(@event.MeasurementId, @event.UserId, @event.MeasuredAt, @event.OccurredAtUtc), ct);
}
