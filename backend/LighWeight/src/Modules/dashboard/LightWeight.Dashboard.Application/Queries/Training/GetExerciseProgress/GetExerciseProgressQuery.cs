using LightWeight.Dashboard.Application.Calculations.Training;
using LightWeight.Dashboard.Application.Projections.Training;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;

/// <summary>
/// The history of one exercise of the user. Null when the user has never performed it; empty lists when it was not
/// performed in the macrocycle asked for
/// </summary>
/// <param name="MacrocycleId">Only the sessions of this macrocycle (null: the whole history)</param>
/// <param name="LocationId">Only the sessions at this location (ignored when UnassignedLocation is true)</param>
/// <param name="UnassignedLocation">When true, only the sessions without location</param>
public sealed record GetExerciseProgressQuery
(
    Guid UserId,
    Guid ExerciseId,
    Guid? MacrocycleId = null,
    Guid? LocationId = null,
    bool UnassignedLocation = false
) : IQuery<ExerciseProgressResponse?>;

/// <param name="Locations">Distinct locations present in the macrocycle/history scope (before location filter), so the UI keeps showing all filter options</param>
/// <param name="HasUnassignedLocation">Whether the macrocycle/history scope has any session without a location</param>
public sealed record ExerciseProgressResponse
(
    Guid ExerciseId,
    string Name,
    List<ProgressionPoint> Progression,
    List<FatigueResponse> Fatigue,
    List<RecentSession> RecentSessions,
    List<TrainingLocationOption>? Locations = null,
    bool HasUnassignedLocation = false
);

public sealed record TrainingLocationOption(Guid Id, string Name);

/// <param name="EstimatedOneRepMax">Best estimated 1RM of the session (null if no set could be estimated)</param>
/// <param name="BestWeight">Highest load moved (null for body weight only)</param>
/// <param name="LowPrecision">Whether the 1RM comes from a long set (reps + RIR over 15)</param>
public sealed record ProgressionPoint
(
    DateTime PerformedAt,
    string SessionName,
    string Zone,
    decimal? EstimatedOneRepMax,
    decimal? BestWeight,
    bool LowPrecision,
    int Motivation,
    int Sleep,
    int Doms,
    Guid? LocationId = null,
    string? LocationName = null
);

/// <param name="Zone">"Strength", "Hypertrophy" or "Endurance"</param>
/// <param name="FirstToSecond">Performance lost from the first to the second set, in %</param>
/// <param name="FirstToLast">Performance lost from the first to the last set, in %</param>
public sealed record FatigueResponse(DateTime PerformedAt, string Zone, decimal FirstToSecond, decimal FirstToLast);

public sealed record RecentSession
(
    DateTime PerformedAt,
    string SessionName,
    string Zone,
    List<RecentSet> Sets,
    Guid? LocationId = null,
    string? LocationName = null
);

public sealed record RecentSet(int Order, decimal Weight, int Repetitions, decimal Rpe, bool IsBodyWeight, string? Technique);
