namespace LightWeight.BodyMetrics.Domain.Exceptions;

public sealed class InvalidPhotoPoseDomainException : BodyMetricsDomainException
{
    public InvalidPhotoPoseDomainException() : base("The photo pose must be Front, Side or Back")
    {
    }
}

public sealed class InvalidPhotoSizeDomainException : BodyMetricsDomainException
{
    public InvalidPhotoSizeDomainException(string variant, int minBytes, int maxBytes)
        : base($"{variant} size must be between {minBytes} and {maxBytes} bytes")
    {
    }
}

public sealed class InvalidPhotoVaultParametersDomainException : BodyMetricsDomainException
{
    public InvalidPhotoVaultParametersDomainException(string message) : base(message)
    {
    }
}
