using LightWeight.shared.Mediator;

namespace LightWeight.Training.Application.Queries.TrainingSessions.GetPreviousPerformance;

/// <summary>
/// For each exercise, the sets of it performed in the most recent session of the active macrocycle that contains it,
/// whatever template that session followed
/// </summary>
/// <param name="ExcludeSessionId">Session to ignore (usually the one in progress)</param>
/// <param name="Before">Only sessions started before this moment (UTC): the start of the session being looked at, so an old
/// session is compared with the one before it and not with a later one. Null = the most recent</param>
/// <param name="LocationId">Preferred location: when set, the most recent session at this location is returned first,
/// falling back to the most recent session at another location (marked with IsFromOtherLocation = true)</param>
public sealed record GetPreviousPerformanceQuery
(
    IReadOnlyCollection<Guid> ExerciseIds,
    Guid? ExcludeSessionId,
    Guid UserId,
    DateTime? Before = null,
    Guid? LocationId = null
) : IQuery<List<GetPreviousPerformanceResponse>>;

/// <param name="PerformedAt">Start of the session the sets belong to</param>
/// <param name="LocationId">Location where that previous performance was recorded (null when unspecified)</param>
/// <param name="LocationName">Name of that location (still resolved even if later soft deleted)</param>
/// <param name="IsFromOtherLocation">True when a specific location was requested and we had to fall back to a different one</param>
public sealed record GetPreviousPerformanceResponse
(
    Guid ExerciseId,
    DateTime PerformedAt,
    List<PreviousSetResponse> Sets,
    Guid? LocationId = null,
    string? LocationName = null,
    bool IsFromOtherLocation = false
);

public sealed record PreviousSetResponse
(
    int Repetitions,
    decimal Weight,
    decimal RPE,
    bool IsBodyWeight,
    IReadOnlyList<PreviousMiniSetResponse>? MiniSets = null
);

public sealed record PreviousMiniSetResponse(int Repetitions, decimal Weight, decimal RPE, bool IsBodyWeight);
