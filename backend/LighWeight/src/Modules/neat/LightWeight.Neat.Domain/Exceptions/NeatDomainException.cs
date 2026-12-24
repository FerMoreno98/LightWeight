using LightWeight.shared.Exceptions;

namespace LightWeight.Neat.Domain.Exceptions;

public abstract class NeatDomainException : BusinessException
{
    protected NeatDomainException(string message) : base(message)
    {
    }
}
