using LightWeight.shared.Exceptions;

namespace LightWeight.Training.Application.Exceptions;

public sealed class TrainingTemplateNotFoundApplicationException : TrainingApplicationException, INotFoundException
{
    public TrainingTemplateNotFoundApplicationException() : base("The trainingTemplate do not correspond to any template")
    {
        
    }
}

public sealed class TemplateOfCurrentWeekApplicationException : TrainingApplicationException
{
    public TemplateOfCurrentWeekApplicationException()
        : base("This is the template of the week in progress: without it, the sessions left this week can't be started. Nothing was deleted")
    {

    }
}
