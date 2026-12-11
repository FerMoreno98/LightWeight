using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Training.GetTrainingLocations;

/// <summary>
/// Distinct training locations present in the user's finished sessions (including soft deleted ones that still appear
/// in history), optionally scoped to a macrocycle. Feeds the location filter in Progreso
/// </summary>
public sealed record GetDashboardTrainingLocationsQuery(Guid UserId, Guid? MacrocycleId = null) : IQuery<DashboardTrainingLocationsResponse>;

public sealed record DashboardTrainingLocationsResponse(List<TrainingLocationOption> Locations, bool HasUnassigned);
