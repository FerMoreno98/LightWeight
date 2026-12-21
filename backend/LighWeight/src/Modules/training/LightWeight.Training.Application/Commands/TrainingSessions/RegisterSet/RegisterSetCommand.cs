using LightWeight.shared.Mediator;

namespace LightWeight.Training.Application.Commands.TrainingSessions.RegisterSet;

/// <summary>
/// Registers a performed set in a session. With TemplateSetId it covers that planned set (possibly with another exercise);
/// with ParentSetId it registers a mini-set (drop, myo-rep or rest-pause, always RPE 10) linked to that main set;
/// without either, it is an extra set. SuperSetGroupId is the superset it was performed in: the planned one, one improvised
/// in the session or none. Returns its id
/// </summary>
public sealed record RegisterSetCommand
(
    Guid TrainingSessionId,
    Guid UserId,
    Guid ExerciseId,
    Guid? TemplateSetId,
    int Repetitions,
    decimal Weight,
    decimal RPE,
    bool IsBodyWeight,
    Guid? SuperSetGroupId = null,
    Guid? ParentSetId = null
) : ICommand<Guid>;
