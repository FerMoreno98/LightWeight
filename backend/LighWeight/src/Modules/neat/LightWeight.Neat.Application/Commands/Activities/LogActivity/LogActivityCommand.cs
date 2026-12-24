using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Commands.Activities.LogActivity;

/// <summary>Adds one time of an activity today. The day is set by the server, never by the client. Returns the times of today</summary>
public sealed record LogActivityCommand(Guid TemplateId, Guid UserId) : ICommand<int>;
