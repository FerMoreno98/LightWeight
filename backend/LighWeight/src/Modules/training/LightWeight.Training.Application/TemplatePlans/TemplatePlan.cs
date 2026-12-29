namespace LightWeight.Training.Application.TemplatePlans;

/// <summary>
/// A whole training template described in one go (sessions, exercises and supersets), before it exists.
/// Shared by the command that creates it and the query that previews it, so both accept exactly the same
/// </summary>
public sealed record TemplatePlan
(
    string Name,
    string VolumeLandmark,
    string TrainingDistribution,
    int DurationInDays,
    List<TemplatePlanSession> Sessions
);

/// <param name="Exercises">In the order they are performed</param>
public sealed record TemplatePlanSession(string Name, List<TemplatePlanExercise> Exercises);

/// <param name="Series">Number of identical planned sets. Different sets of an exercise go in separate entries</param>
/// <param name="AimMuscleGroups">Groups the sets count for. Null or empty: the primary groups of the exercise</param>
/// <param name="Technique">DropSet, Cluster, MyoRep or RestPause (null: none)</param>
/// <param name="SuperSet">Any label: the entries of the same session that share it form a superset</param>
public sealed record TemplatePlanExercise
(
    Guid ExerciseId,
    int Series,
    int MinReps,
    int MaxReps,
    decimal ExpectedRPE,
    List<string>? AimMuscleGroups = null,
    string? Technique = null,
    string? SuperSet = null
)
{
    /// <summary>The label that identifies the superset, to compare ignoring case (null: none)</summary>
    public string? SuperSetLabel => string.IsNullOrWhiteSpace(SuperSet) ? null : SuperSet.Trim();
}
