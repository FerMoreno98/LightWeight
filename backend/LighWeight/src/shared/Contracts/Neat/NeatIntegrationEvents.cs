namespace LightWeight.shared.Contracts.Neat;

// An activity of a day is published with all its values when it is logged, when they change and on a rebuild:
// consumers upsert by ActivityLogId. Date is a calendar day of the user (Europe/Madrid), without time

/// <summary>What the user has done of an activity in a day: how many times and the approximate kcal of each one</summary>
public sealed record ActivityRecordedIntegrationEvent(
    Guid     ActivityLogId,
    Guid     UserId,
    DateOnly Date,
    string   Name,
    int      Times,
    int      CaloriesPerTime,
    int?     MinutesPerTime,
    DateTime OccurredAtUtc) : IIntegrationEvent
{
    public string EventName => EventNames.Neat.ActivityRecorded;
}

/// <summary>The activity of a day has been deleted</summary>
public sealed record ActivityDeletedIntegrationEvent(
    Guid     ActivityLogId,
    Guid     UserId,
    DateOnly Date,
    DateTime OccurredAtUtc) : IIntegrationEvent
{
    public string EventName => EventNames.Neat.ActivityDeleted;
}
