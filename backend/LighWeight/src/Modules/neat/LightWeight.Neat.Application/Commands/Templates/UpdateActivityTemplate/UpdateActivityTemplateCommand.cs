using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Commands.Templates.UpdateActivityTemplate;

/// <summary>Replaces the values of an activity. The days already logged do not change</summary>
public sealed record UpdateActivityTemplateCommand(Guid TemplateId, Guid UserId, string Name, int CaloriesPerTime, int? MinutesPerTime, string? Description) : ICommand;
