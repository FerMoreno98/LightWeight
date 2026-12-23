namespace LightWeight.BodyMetrics.Domain.Exceptions;

public sealed class UserIdEmptyDomainException : BodyMetricsDomainException
{
    public UserIdEmptyDomainException() : base("The measurement must belong to a user")
    {

    }
}
public sealed class MeasureOutOfRangeDomainException : BodyMetricsDomainException
{
    public MeasureOutOfRangeDomainException(string measure, decimal min, decimal max)
        : base($"{measure} must be between {min} and {max}")
    {

    }
}
public sealed class MeasuredInTheFutureDomainException : BodyMetricsDomainException
{
    public MeasuredInTheFutureDomainException() : base("A measurement cannot be taken in the future")
    {

    }
}
public sealed class NoPerimeterMeasuredDomainException : BodyMetricsDomainException
{
    public NoPerimeterMeasuredDomainException() : base("It is necessary to register at least one perimeter")
    {

    }
}
public sealed class NoSkinFoldMeasuredDomainException : BodyMetricsDomainException
{
    public NoSkinFoldMeasuredDomainException() : base("It is necessary to register at least one skinfold")
    {

    }
}
public sealed class InvalidBodyFatSourceDomainException : BodyMetricsDomainException
{
    public InvalidBodyFatSourceDomainException() : base("The body fat measurement source is not valid")
    {

    }
}
public sealed class InvalidBodyFatRangeDomainException : BodyMetricsDomainException
{
    public InvalidBodyFatRangeDomainException(string message) : base(message)
    {

    }
}
public sealed class BodyFatNotesTooLongDomainException : BodyMetricsDomainException
{
    public BodyFatNotesTooLongDomainException(int maxLength)
        : base($"Body fat notes cannot exceed {maxLength} characters")
    {

    }
}
