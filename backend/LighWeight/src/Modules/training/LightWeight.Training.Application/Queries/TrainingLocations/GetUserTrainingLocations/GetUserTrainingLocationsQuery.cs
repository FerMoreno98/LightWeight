using LightWeight.shared.Mediator;

namespace LightWeight.Training.Application.Queries.TrainingLocations.GetUserTrainingLocations;

public sealed record GetUserTrainingLocationsQuery(Guid UserId) : IQuery<List<TrainingLocationResponse>>;

public sealed record TrainingLocationResponse(Guid Id, string Name);
