using LightWeight.Neat.Domain.Events;
using LightWeight.shared.Contracts.Neat;

namespace LightWeight.Neat.Application.Events;

/// <summary>Builds the "Recorded" integration event, both from the domain events and on a rebuild</summary>
internal static class NeatIntegrationEventMapper
{
    public static ActivityRecordedIntegrationEvent ActivityRecorded(ActivitySnapshot activity, DateTime occurredAtUtc)
        => new(activity.ActivityLogId, activity.UserId, activity.Date, activity.Name, activity.Times,
            activity.CaloriesPerTime, activity.MinutesPerTime, occurredAtUtc);
}
