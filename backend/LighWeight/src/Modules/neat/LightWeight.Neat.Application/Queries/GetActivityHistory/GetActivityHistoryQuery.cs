using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Queries.GetActivityHistory;

/// <summary>The latest logged activities of the user, from the most recent day</summary>
public sealed record GetActivityHistoryQuery(Guid UserId) : IQuery<List<ActivityResponse>>
{
    /// <summary>The history is to check and correct the recent days; the whole evolution is shown by the dashboard</summary>
    public const int Count = 30;
}

/// <param name="Date">Calendar day of the user (Europe/Madrid)</param>
public sealed record ActivityResponse
(
    Guid Id,
    DateOnly Date,
    string Name,
    int Times,
    int CaloriesPerTime,
    int? MinutesPerTime,
    int TotalCalories
);
