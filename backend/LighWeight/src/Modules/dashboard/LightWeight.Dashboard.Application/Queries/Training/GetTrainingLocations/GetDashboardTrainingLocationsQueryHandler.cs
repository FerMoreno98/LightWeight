using LightWeight.Dashboard.Application.Projections.Training;
using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Training.GetTrainingLocations;

public sealed class GetDashboardTrainingLocationsQueryHandler : IQueryHandler<GetDashboardTrainingLocationsQuery, DashboardTrainingLocationsResponse>
{
    private readonly ITrainingProjectionStore _store;

    public GetDashboardTrainingLocationsQueryHandler(ITrainingProjectionStore store)
        => _store = store;

    public async Task<DashboardTrainingLocationsResponse> HandleAsync(GetDashboardTrainingLocationsQuery query, CancellationToken ct = default)
    {
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        var sessions = await _store.GetSessionsAsync(query.UserId, ct);
        var scoped = query.MacrocycleId is { } macrocycleId
            ? sessions.Where(s => s.MacrocycleId == macrocycleId).ToList()
            : sessions;

        var locations = scoped
            .Where(s => s.LocationId is not null)
            .GroupBy(s => s.LocationId!.Value)
            .Select(g => new TrainingLocationOption(g.Key, g.Last().LocationName ?? ""))
            .OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        bool hasUnassigned = scoped.Any(s => s.LocationId is null);

        return new DashboardTrainingLocationsResponse(locations, hasUnassigned);
    }
}
