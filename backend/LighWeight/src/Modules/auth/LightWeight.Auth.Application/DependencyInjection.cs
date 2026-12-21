// LightWeight.Auth.Application/DependencyInjection.cs
using LightWeight.Auth.Application.Commands.LoginOtp.SendOtpCode;
using LightWeight.Auth.Application.Commands.LoginOtp.VerifyOtpCode;
using LightWeight.Auth.Application.Commands.LoginWithRefreshToken;
using LightWeight.Auth.Application.Commands.Logout;
using LightWeight.Auth.Application.Commands.OAuth.ApproveOAuthAuthorization;
using LightWeight.Auth.Application.Commands.OAuth.ExchangeOAuthCode;
using LightWeight.Auth.Application.Commands.OAuth.RefreshOAuthToken;
using LightWeight.Auth.Application.Commands.OAuth.RegisterOAuthClient;
using LightWeight.Auth.Application.Commands.OAuth.RevokeOAuthToken;
using LightWeight.Auth.Application.Commands.OAuth.RevokeUserOAuthConnection;
using LightWeight.Auth.Application.Commands.PersonalAccessTokens.CreatePersonalAccessToken;
using LightWeight.Auth.Application.Commands.PersonalAccessTokens.RevokePersonalAccessToken;
using LightWeight.Auth.Application.Events;
using LightWeight.Auth.Application.Queries.OAuth.GetOAuthAuthorizationInfo;
using LightWeight.Auth.Application.Queries.OAuth.GetUserOAuthConnections;
using LightWeight.Auth.Application.Queries.PersonalAccessTokens.GetUserPersonalAccessTokens;
using LightWeight.Auth.Application.Queries.PersonalAccessTokens.ValidatePersonalAccessToken;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Events;
using FluentValidation;
using LightWeight.shared.Behavior;
using LightWeight.shared.Mediator;
using LightWeight.shared.Messaging;
using Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddAuthApplication(this IServiceCollection services)
    {
        services.AddScoped<IMediator, Mediator>();

        // Shared by every module: only once, or the validation would run once per registration
        if (!services.Any(d => d.ServiceType == typeof(IPipelineBehavior<>) && d.ImplementationType == typeof(ValidationPipelineBehavior<>)))
            services.AddScoped(typeof(IPipelineBehavior<>), typeof(ValidationPipelineBehavior<>));
        if (!services.Any(d => d.ServiceType == typeof(IPipelineBehavior<,>) && d.ImplementationType == typeof(ValidationPipelineBehavior<,>)))
            services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationPipelineBehavior<,>));
        services.AddValidatorsFromAssembly(typeof(SendOtpCodeCommand).Assembly);

        services.AddScoped<ICommandHandler<SendOtpCodeCommand>, SendOtpCodeCommandHandler>();
        services.AddScoped<ICommandHandler<VerifyOtpCodeCommand, OtpLoginResult>, VerifyOtpCodeCommandHandler>();
        services.AddScoped<ICommandHandler<LoginWithRefreshTokenCommand, LoginRefreshTokenResult>, LoginWithRefreshTokenCommandHandler>();
        services.AddScoped<ICommandHandler<LogoutCommand>, LogoutCommandHandler>();
        services.AddScoped<ICommandHandler<CreatePersonalAccessTokenCommand, CreatePersonalAccessTokenResult>, CreatePersonalAccessTokenCommandHandler>();
        services.AddScoped<ICommandHandler<RevokePersonalAccessTokenCommand>, RevokePersonalAccessTokenCommandHandler>();
        services.AddScoped<IQueryHandler<GetUserPersonalAccessTokensQuery, List<PersonalAccessTokenSummary>>, GetUserPersonalAccessTokensQueryHandler>();
        services.AddScoped<IQueryHandler<ValidatePersonalAccessTokenQuery, ValidatedPersonalAccessTokenResult?>, ValidatePersonalAccessTokenQueryHandler>();

        // OAuth 2.1 + PKCE for remote MCP clients
        services.AddScoped<ICommandHandler<RegisterOAuthClientCommand, RegisterOAuthClientResult>, RegisterOAuthClientCommandHandler>();
        services.AddScoped<ICommandHandler<ApproveOAuthAuthorizationCommand, ApproveOAuthAuthorizationResult>, ApproveOAuthAuthorizationCommandHandler>();
        services.AddScoped<ICommandHandler<ExchangeOAuthCodeCommand, OAuthTokenResult>, ExchangeOAuthCodeCommandHandler>();
        services.AddScoped<ICommandHandler<RefreshOAuthTokenCommand, OAuthTokenResult>, RefreshOAuthTokenCommandHandler>();
        services.AddScoped<ICommandHandler<RevokeOAuthTokenCommand>, RevokeOAuthTokenCommandHandler>();
        services.AddScoped<ICommandHandler<RevokeUserOAuthConnectionCommand>, RevokeUserOAuthConnectionCommandHandler>();
        services.AddScoped<IQueryHandler<GetOAuthAuthorizationInfoQuery, OAuthAuthorizationInfoResult>, GetOAuthAuthorizationInfoQueryHandler>();
        services.AddScoped<IQueryHandler<GetUserOAuthConnectionsQuery, List<UserOAuthConnectionSummary>>, GetUserOAuthConnectionsQueryHandler>();
        services.AddScoped<IEventPublisher, EventPublisher>();
        services.AddScoped<IDomainEventHandler<UserCreatedDomainEvent>, UserCreatedDomainEventHandler>();


        return services;
    }
}