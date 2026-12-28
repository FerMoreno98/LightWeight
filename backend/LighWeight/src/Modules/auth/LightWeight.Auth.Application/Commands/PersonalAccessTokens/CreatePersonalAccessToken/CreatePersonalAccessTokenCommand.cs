using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Commands.PersonalAccessTokens.CreatePersonalAccessToken;

/// <param name="AllowTrainingWrite">Also lets the client change the training planning. Off unless the user asks for it</param>
public sealed record CreatePersonalAccessTokenCommand
(
    Guid UserId,
    string Name,
    DateTime? ExpiresAt = null,
    bool AllowTrainingWrite = false
) : ICommand<CreatePersonalAccessTokenResult>;

/// <summary>
/// Returned once on creation. <see cref="PlainToken"/> is never stored and cannot be retrieved again
/// </summary>
public sealed record CreatePersonalAccessTokenResult
(
    Guid Id,
    string Name,
    string TokenPrefix,
    string PlainToken,
    string[] Scopes,
    DateTime CreatedAt,
    DateTime? ExpiresAt
);
