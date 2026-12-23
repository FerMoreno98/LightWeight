using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.CorrectBodyFat;

public sealed record CorrectBodyFatCommand(
    Guid MeasurementId,
    Guid UserId,
    decimal Percentage,
    BodyFatSource Source,
    DateTime MeasuredAt,
    decimal? MinPercentage = null,
    decimal? MaxPercentage = null,
    int? ReliabilityScore = null,
    string? Notes = null) : ICommand;
