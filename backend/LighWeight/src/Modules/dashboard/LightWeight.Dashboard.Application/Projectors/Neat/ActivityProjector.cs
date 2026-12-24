using LightWeight.Dashboard.Application.Projections.Neat;
using LightWeight.shared.Contracts.Neat;
using LightWeight.shared.Messaging;

namespace LightWeight.Dashboard.Application.Projectors.Neat;

/// <summary>"Recorded" (new, changed or rebuild) always upserts; "Deleted" removes the activity if it is there</summary>
public sealed class ActivityProjector :
    IIntegrationEventHandler<ActivityRecordedIntegrationEvent>,
    IIntegrationEventHandler<ActivityDeletedIntegrationEvent>
{
    private readonly IActivityProjectionStore _store;

    public ActivityProjector(IActivityProjectionStore store)
        => _store = store;

    public Task HandleAsync(ActivityRecordedIntegrationEvent @event, CancellationToken ct = default)
        => _store.UpsertAsync(new ActivityProjection
        {
            ActivityLogId = @event.ActivityLogId,
            UserId = @event.UserId,
            Date = @event.Date,
            Name = @event.Name,
            Times = @event.Times,
            CaloriesPerTime = @event.CaloriesPerTime,
            MinutesPerTime = @event.MinutesPerTime
        }, ct);

    public Task HandleAsync(ActivityDeletedIntegrationEvent @event, CancellationToken ct = default)
        => _store.DeleteAsync(@event.ActivityLogId, @event.UserId, ct);
}
