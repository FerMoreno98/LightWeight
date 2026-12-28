namespace LightWeight.Training.Domain.Exceptions;

public sealed class InvalidVolumeRangeDomainException : TrainingDomainException
{
    public InvalidVolumeRangeDomainException() : base("A volume range can't be negative or inverted, and the landmarks must go in order")
    {

    }
}
