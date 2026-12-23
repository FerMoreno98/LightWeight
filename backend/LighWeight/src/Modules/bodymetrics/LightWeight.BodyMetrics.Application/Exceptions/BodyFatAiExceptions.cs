using LightWeight.shared.Exceptions;

namespace LightWeight.BodyMetrics.Application.Exceptions;

public sealed class BodyFatAiDisabledApplicationException : BusinessException, IServiceUnavailableException
{
    public BodyFatAiDisabledApplicationException()
        : base("La estimación de grasa corporal con IA no está configurada en este servidor")
    {
    }
}

public sealed class BodyFatEstimationQuotaExceededApplicationException : BusinessException, ITooManyRequestsException
{
    public BodyFatEstimationQuotaExceededApplicationException(string message) : base(message)
    {
    }
}

public sealed class BodyFatAiProviderApplicationException : BusinessException, IServiceUnavailableException
{
    public BodyFatAiProviderApplicationException(string message) : base(message)
    {
    }
}

public sealed class InvalidBodyFatEstimationPhotosApplicationException : BusinessException
{
    public InvalidBodyFatEstimationPhotosApplicationException(string message) : base(message)
    {
    }
}
