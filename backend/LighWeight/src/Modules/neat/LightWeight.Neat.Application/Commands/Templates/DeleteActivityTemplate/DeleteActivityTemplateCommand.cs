using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Commands.Templates.DeleteActivityTemplate;

/// <summary>Hides an activity. The days already logged are kept</summary>
public sealed record DeleteActivityTemplateCommand(Guid TemplateId, Guid UserId) : ICommand;
