using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Commands.Templates.CreateActivityTemplate;

/// <summary>Creates an activity of the user; its name cannot be repeated</summary>
public sealed record CreateActivityTemplateCommand(Guid UserId, string Name, int CaloriesPerTime, int? MinutesPerTime, string? Description) : ICommand<Guid>;
