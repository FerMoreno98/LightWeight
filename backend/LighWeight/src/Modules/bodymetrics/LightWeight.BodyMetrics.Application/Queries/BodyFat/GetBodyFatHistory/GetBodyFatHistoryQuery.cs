using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatHistory;

/// <summary>Latest body fat measurements of a user (for correcting recent entries; long-term evolution belongs to the Dashboard)</summary>
public sealed record GetBodyFatHistoryQuery(Guid UserId) : IQuery<List<BodyFatResponse>>
{
    public const int Count = 10;
}

public sealed record BodyFatResponse(
    Guid Id,
    DateTime MeasuredAt,
    decimal Percentage,
    BodyFatSource Source,
    decimal? MinPercentage,
    decimal? MaxPercentage,
    int? ReliabilityScore,
    string? Notes);
