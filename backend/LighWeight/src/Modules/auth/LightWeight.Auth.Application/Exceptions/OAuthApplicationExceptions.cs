using LightWeight.shared.Exceptions;

namespace LightWeight.Auth.Application.Exceptions;

public sealed class OAuthConnectionNotFoundException : AuthApplicationException, INotFoundException
{
    public OAuthConnectionNotFoundException()
        : base("OAuth connection not found") { }
}
