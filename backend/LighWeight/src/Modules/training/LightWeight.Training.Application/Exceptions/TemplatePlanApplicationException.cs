using LightWeight.shared.Exceptions;

namespace LightWeight.Training.Application.Exceptions;

/// <summary>Different from "program not found": the way out is creating a program, not choosing another one</summary>
public sealed class UserWithoutProgramsApplicationException : TrainingApplicationException, INotFoundException
{
    public UserWithoutProgramsApplicationException() : base("The user has no programs yet: a program must be created before adding templates")
    {

    }
}

/// <summary>Lists every missing exercise, so the plan can be fixed in one go</summary>
public sealed class PlannedExercisesNotFoundApplicationException : TrainingApplicationException, INotFoundException
{
    public PlannedExercisesNotFoundApplicationException(IEnumerable<Guid> exerciseIds)
        : base($"These exercises do not exist: {string.Join(", ", exerciseIds)}")
    {

    }
}

public sealed class MuscleGroupNotWorkedByExerciseApplicationException : TrainingApplicationException
{
    public MuscleGroupNotWorkedByExerciseApplicationException(string exerciseName, IEnumerable<string> allowedGroups)
        : base($"\"{exerciseName}\" can only aim at these muscle groups: {string.Join(", ", allowedGroups)}")
    {

    }
}

public sealed class PlannedSetsNotFoundApplicationException : TrainingApplicationException, INotFoundException
{
    public PlannedSetsNotFoundApplicationException(Guid setId) : base($"There is no planned set {setId} in this template or session")
    {

    }
}

public sealed class TemplateChangesLeaveItEmptyApplicationException : TrainingApplicationException
{
    public TemplateChangesLeaveItEmptyApplicationException()
        : base("The changes would leave a session without sets or the template without sessions. Remove the whole session or delete the template instead")
    {

    }
}

public sealed class TemplateTooBigApplicationException : TrainingApplicationException
{
    public TemplateTooBigApplicationException(int maxSessions, int maxSets)
        : base($"A template can't have more than {maxSessions} sessions or {maxSets} sets")
    {

    }
}
