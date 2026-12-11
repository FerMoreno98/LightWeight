using LightWeight.shared.Exceptions;

namespace LightWeight.Training.Application.Exceptions;

public sealed class TrainingLocationNotFoundApplicationException : TrainingApplicationException, INotFoundException
{
    public TrainingLocationNotFoundApplicationException() : base("Training location not found")
    {
    }
}

public sealed class TrainingLocationAlreadyExistsApplicationException : TrainingApplicationException, IConflictException
{
    public TrainingLocationAlreadyExistsApplicationException() : base("A training location with this name already exists")
    {
    }
}
