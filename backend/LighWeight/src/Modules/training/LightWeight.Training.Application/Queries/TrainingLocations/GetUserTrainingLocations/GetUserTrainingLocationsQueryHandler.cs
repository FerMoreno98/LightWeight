using LightWeight.shared.Mediator;
using LightWeight.Training.Domain.Repositories;

namespace LightWeight.Training.Application.Queries.TrainingLocations.GetUserTrainingLocations;

public sealed class GetUserTrainingLocationsQueryHandler : IQueryHandler<GetUserTrainingLocationsQuery, List<TrainingLocationResponse>>
{
    private readonly ITrainingLocationRepository _locations;

    public GetUserTrainingLocationsQueryHandler(ITrainingLocationRepository locations)
    {
        _locations = locations;
    }

    public async Task<List<TrainingLocationResponse>> HandleAsync(GetUserTrainingLocationsQuery query, CancellationToken ct = default)
    {
        var locations = await _locations.GetByUserIdAsync(query.UserId);
        return locations
            .Select(l => new TrainingLocationResponse(l.Id, l.Name))
            .ToList();
    }
}
