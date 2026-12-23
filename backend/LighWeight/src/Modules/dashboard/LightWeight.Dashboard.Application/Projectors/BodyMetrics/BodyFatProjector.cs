using LightWeight.Dashboard.Application.Projections.BodyMetrics;
using LightWeight.shared.Contracts.BodyMetrics;
using LightWeight.shared.Messaging;

namespace LightWeight.Dashboard.Application.Projectors.BodyMetrics;

/// <summary>Keeps the body fat projection in sync with bodymetrics. "Recorded" always upserts</summary>
public sealed class BodyFatProjector :
    IIntegrationEventHandler<BodyFatRecordedIntegrationEvent>,
    IIntegrationEventHandler<BodyFatDeletedIntegrationEvent>
{
    private readonly IBodyMetricsProjectionStore _store;

    public BodyFatProjector(IBodyMetricsProjectionStore store)
        => _store = store;

    public Task HandleAsync(BodyFatRecordedIntegrationEvent @event, CancellationToken ct = default)
        => _store.UpsertBodyFatAsync(new BodyFatProjection
        {
            MeasurementId = @event.MeasurementId,
            UserId = @event.UserId,
            MeasuredAt = @event.MeasuredAt,
            Percentage = @event.Percentage,
            Source = @event.Source,
            MinPercentage = @event.MinPercentage,
            MaxPercentage = @event.MaxPercentage,
            ReliabilityScore = @event.ReliabilityScore,
            Notes = @event.Notes
        }, ct);

    public Task HandleAsync(BodyFatDeletedIntegrationEvent @event, CancellationToken ct = default)
        => _store.DeleteBodyFatAsync(@event.MeasurementId, @event.UserId, ct);
}
