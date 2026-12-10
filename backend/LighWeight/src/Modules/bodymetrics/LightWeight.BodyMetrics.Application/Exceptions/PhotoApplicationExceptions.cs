using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.shared.Exceptions;

namespace LightWeight.BodyMetrics.Application.Exceptions;

public sealed class PhotoVaultNotFoundApplicationException : BodyMetricsApplicationException, INotFoundException
{
    public PhotoVaultNotFoundApplicationException() : base("Photo vault not found")
    {
    }
}

public sealed class PhotoVaultAlreadyExistsApplicationException : BodyMetricsApplicationException, IConflictException
{
    public PhotoVaultAlreadyExistsApplicationException() : base("A photo vault already exists for this user")
    {
    }
}

public sealed class PhotoNotFoundApplicationException : BodyMetricsApplicationException, INotFoundException
{
    public PhotoNotFoundApplicationException() : base("Progress photo not found")
    {
    }
}

public sealed class PhotoFileNotFoundApplicationException : BodyMetricsApplicationException, INotFoundException
{
    public PhotoFileNotFoundApplicationException() : base("Progress photo file not found")
    {
    }
}

public sealed class PhotoQuotaExceededApplicationException : BodyMetricsApplicationException, IConflictException
{
    public PhotoQuotaExceededApplicationException()
        : base($"Maximum number of progress photos ({ProgressPhoto.MaxPhotosPerUser}) reached")
    {
    }
}
