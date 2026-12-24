namespace LightWeight.Dashboard.Application.Projections.Neat;

/// <summary>What a user did of an activity in a day (from Neat)</summary>
public sealed class ActivityProjection
{
    /// <summary>Id of the log in Neat: the key of the upsert</summary>
    public Guid ActivityLogId { get; set; }
    public Guid UserId { get; set; }
    /// <summary>Calendar day of the user (Europe/Madrid)</summary>
    public DateOnly Date { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Times { get; set; }
    /// <summary>Approximate kcal of each time</summary>
    public int CaloriesPerTime { get; set; }
    public int? MinutesPerTime { get; set; }
}

/// <summary>Persistence of the logged activities. Each operation saves at once</summary>
public interface IActivityProjectionStore
{
    Task UpsertAsync(ActivityProjection projection, CancellationToken ct = default);
    /// <summary>Only the row of that user: an event can never remove another user's activity</summary>
    Task DeleteAsync(Guid activityLogId, Guid userId, CancellationToken ct = default);
    Task ClearUserAsync(Guid userId, CancellationToken ct = default);
    /// <summary>Every activity of the user, from the oldest</summary>
    Task<List<ActivityProjection>> GetOfAUserAsync(Guid userId, CancellationToken ct = default);
}
