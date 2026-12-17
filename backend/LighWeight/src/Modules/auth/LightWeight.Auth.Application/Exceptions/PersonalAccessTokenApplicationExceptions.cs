using LightWeight.shared.Exceptions;

namespace LightWeight.Auth.Application.Exceptions;

public sealed class PersonalAccessTokenNotFoundException : AuthApplicationException, INotFoundException
{
    public PersonalAccessTokenNotFoundException()
        : base("Personal access token not found") { }
}
