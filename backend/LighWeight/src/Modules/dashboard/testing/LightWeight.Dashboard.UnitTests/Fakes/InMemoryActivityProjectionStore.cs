using LightWeight.Dashboard.Application.Projections.Neat;

namespace LightWeight.Dashboard.UnitTests.Fakes;

/// <summary>Store with the same semantics as the real one (upsert by ActivityLogId, deletes filtered by user), kept in memory</summary>
internal sealed class InMemoryActivityProjectionStore : IActivityProjectionStore
{
    public Dictionary<Guid, ActivityProjection> Activities { get; } = [];

    /// <summary>Test helper: an activity done by the user that day</summary>
    public void Add(Guid userId, DateOnly date, int times, int caloriesPerTime, string name = "Protocolo teletrabajo")
    {
        Guid id = Guid.CreateVersion7();
        Activities[id] = new ActivityProjection { ActivityLogId = id, UserId = userId, Date = date, Name = name, Times = times, CaloriesPerTime = caloriesPerTime };
    }

    public Task UpsertAsync(ActivityProjection projection, CancellationToken ct = default)
    {
        Activities[projection.ActivityLogId] = projection;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid activityLogId, Guid userId, CancellationToken ct = default)
    {
        if (Activities.TryGetValue(activityLogId, out var activity) && activity.UserId == userId)
            Activities.Remove(activityLogId);
        return Task.CompletedTask;
    }

    public Task ClearUserAsync(Guid userId, CancellationToken ct = default)
    {
        foreach (Guid id in Activities.Values.Where(a => a.UserId == userId).Select(a => a.ActivityLogId).ToList())
            Activities.Remove(id);
        return Task.CompletedTask;
    }

    public Task<List<ActivityProjection>> GetOfAUserAsync(Guid userId, CancellationToken ct = default)
        => Task.FromResult(Activities.Values.Where(a => a.UserId == userId).OrderBy(a => a.Date).ToList());
}
