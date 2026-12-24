using LightWeight.shared.Exceptions;

namespace LightWeight.Neat.Application.Exceptions;

public abstract class NeatApplicationException : BusinessException
{
    protected NeatApplicationException(string message) : base(message)
    {
    }
}

public sealed class ActivityTemplateNotFoundApplicationException : NeatApplicationException, INotFoundException
{
    public ActivityTemplateNotFoundApplicationException() : base("Activity template not found")
    {
    }
}

public sealed class ActivityTemplateAlreadyExistsApplicationException : NeatApplicationException, IConflictException
{
    public ActivityTemplateAlreadyExistsApplicationException() : base("An activity with this name already exists")
    {
    }
}

public sealed class ActivityNotFoundApplicationException : NeatApplicationException, INotFoundException
{
    public ActivityNotFoundApplicationException() : base("Logged activity not found")
    {
    }
}

public sealed class ActivityAlreadyLoggedApplicationException : NeatApplicationException, IConflictException
{
    public ActivityAlreadyLoggedApplicationException() : base("This activity is already logged on that day")
    {
    }
}
