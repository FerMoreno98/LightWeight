using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.DeleteBodyFat;

public sealed record DeleteBodyFatCommand(Guid MeasurementId, Guid UserId) : ICommand;
