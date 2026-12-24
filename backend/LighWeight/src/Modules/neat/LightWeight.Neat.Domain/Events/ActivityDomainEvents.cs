using LightWeight.shared.BuildingBlocks;

namespace LightWeight.Neat.Domain.Events;

/// <summary>Values of a log when the event was raised</summary>
public sealed record ActivitySnapshot(Guid ActivityLogId, Guid UserId, DateOnly Date, string Name, int Times, int CaloriesPerTime, int? MinutesPerTime);

/// <summary>An activity has been logged or its values have changed; it carries the current ones</summary>
public sealed record ActivityRecordedDomainEvent(ActivitySnapshot Activity) : DomainEvent;

/// <summary>The activity of a day has been deleted</summary>
public sealed record ActivityDeletedDomainEvent(Guid ActivityLogId, Guid UserId, DateOnly Date) : DomainEvent;
