using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.RegisterBodyFat;

public sealed record RegisterBodyFatCommand(
    Guid UserId,
    decimal Percentage,
    BodyFatSource Source,
    DateTime MeasuredAt,
    decimal? MinPercentage = null,
    decimal? MaxPercentage = null,
    int? ReliabilityScore = null,
    string? Notes = null) : ICommand<Guid>;
