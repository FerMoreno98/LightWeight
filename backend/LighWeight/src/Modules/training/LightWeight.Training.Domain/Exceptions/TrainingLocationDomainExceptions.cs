using LightWeight.shared.Exceptions;

namespace LightWeight.Training.Domain.Exceptions;

public sealed class TrainingLocationDeletedDomainException : TrainingDomainException, IConflictException
{
    public TrainingLocationDeletedDomainException() : base("The training location has been deleted")
    {
    }
}
