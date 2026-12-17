using LightWeight.Auth.Domain.Aggregates;

namespace LightWeight.Auth.Domain.Exceptions;

public sealed class PersonalAccessTokenUserRequiredException : AuthDomainException
{
    public PersonalAccessTokenUserRequiredException()
        : base("User is required to create a personal access token") { }
}

public sealed class PersonalAccessTokenNameInvalidException : AuthDomainException
{
    public PersonalAccessTokenNameInvalidException()
        : base($"Token name is required and must be at most {PersonalAccessToken.MaxNameLength} characters") { }
}

public sealed class PersonalAccessTokenSecretInvalidException : AuthDomainException
{
    public PersonalAccessTokenSecretInvalidException()
        : base("Token prefix and hash are required") { }
}

public sealed class PersonalAccessTokenScopeInvalidException : AuthDomainException
{
    public PersonalAccessTokenScopeInvalidException()
        : base("One or more requested scopes are not valid") { }
}

public sealed class PersonalAccessTokenExpirationInvalidException : AuthDomainException
{
    public PersonalAccessTokenExpirationInvalidException()
        : base("Token expiration date must be in the future") { }
}

public sealed class PersonalAccessTokenLimitReachedException : AuthDomainException
{
    public PersonalAccessTokenLimitReachedException()
        : base($"You can have at most {PersonalAccessToken.MaxActiveTokensPerUser} active personal access tokens") { }
}

public sealed class PersonalAccessTokenAlreadyRevokedException : AuthDomainException
{
    public PersonalAccessTokenAlreadyRevokedException()
        : base("Personal access token is already revoked") { }
}
