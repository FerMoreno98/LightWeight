using LightWeight.Neat.Domain.Aggregates;
using LightWeight.shared.Exceptions;

namespace LightWeight.Neat.Domain.Exceptions;

public sealed class UserIdEmptyDomainException : NeatDomainException
{
    public UserIdEmptyDomainException() : base("The activity must belong to a user")
    {
    }
}

public sealed class ActivityNameEmptyDomainException : NeatDomainException
{
    public ActivityNameEmptyDomainException() : base("The activity must have a name")
    {
    }
}

public sealed class InvalidActivityCaloriesDomainException : NeatDomainException
{
    public InvalidActivityCaloriesDomainException()
        : base($"The kcal of each time must be between 1 and {ActivityLimits.MaxCaloriesPerTime}")
    {
    }
}

public sealed class InvalidActivityMinutesDomainException : NeatDomainException
{
    public InvalidActivityMinutesDomainException()
        : base($"The minutes of each time must be between 1 and {ActivityLimits.MaxMinutesPerTime}")
    {
    }
}

public sealed class InvalidActivityTimesDomainException : NeatDomainException
{
    public InvalidActivityTimesDomainException()
        : base($"The times in a day must be between 1 and {ActivityLimits.MaxTimes}")
    {
    }
}

public sealed class ActivityInTheFutureDomainException : NeatDomainException
{
    public ActivityInTheFutureDomainException(DateOnly date) : base($"The day {date:yyyy-MM-dd} has not arrived yet")
    {
    }
}

public sealed class ActivityTemplateDeletedDomainException : NeatDomainException, IConflictException
{
    public ActivityTemplateDeletedDomainException() : base("The activity template has been deleted")
    {
    }
}
