using LightWeight.Training.Domain.Aggregates;

namespace LightWeight.Training.Domain.Repositories;

/// <summary>Every read of a session loads its sets</summary>
public interface ITrainingSessionRepository
{
    Task AddAsync(TrainingSession trainingSession, CancellationToken cancellationToken);
    /// <summary>Deletes the session; its sets are deleted with it</summary>
    void Remove(TrainingSession trainingSession);
    Task<TrainingSession?> GetByIdAsync(Guid TrainingSessionId);
    Task<List<TrainingSession>> GetByMicrocycleIdAsync(Guid MicrocycleId);
    /// <summary>The session of a week that follows the given session of the template (there is at most one)</summary>
    Task<TrainingSession?> GetByMicrocycleAndTemplateSessionAsync(Guid MicrocycleId, Guid TemplateSessionId);
    /// <summary>Every finished session of the user, from the oldest. Only used to publish them again when the dashboard rebuilds</summary>
    Task<List<TrainingSession>> GetFinishedOfAUserAsync(Guid UserId);
    /// <summary>Location of the user's most recent session (null when none or when that session had no location)</summary>
    Task<Guid?> GetLastLocationIdOfAUserAsync(Guid UserId);
    /// <summary>
    /// For each (exercise, location), the sets performed in the most recent session of the given weeks that contains it.
    /// Returning one entry per location lets the query prefer the current location and fall back to another one
    /// </summary>
    /// <param name="MicrocycleIds">Weeks to search in (e.g. the weeks of the active macrocycle)</param>
    /// <param name="ExerciseIds">Exercises to look for</param>
    /// <param name="ExcludeSessionId">Session to ignore (usually the one in progress)</param>
    /// <param name="Before">Only sessions started before this moment (UTC), to compare an old session with the one before it; null = any</param>
    Task<List<ExercisePerformance>> GetLastSetsOfExercisesAsync
    (
        IReadOnlyCollection<Guid> MicrocycleIds,
        IReadOnlyCollection<Guid> ExerciseIds,
        Guid? ExcludeSessionId,
        DateTime? Before = null
    );
}

/// <summary>Sets of an exercise performed in one session (main sets, each carrying its mini-sets if any)</summary>
public sealed record ExercisePerformance(Guid ExerciseId, Guid TrainingSessionId, DateTime PerformedAt, IReadOnlyList<PerformedSet> Sets, Guid? LocationId = null);

public sealed record PerformedSet(int Repetitions, decimal Weight, decimal RPE, bool IsBodyWeight, IReadOnlyList<PerformedMiniSet>? MiniSets = null);

public sealed record PerformedMiniSet(int Repetitions, decimal Weight, decimal RPE, bool IsBodyWeight);
