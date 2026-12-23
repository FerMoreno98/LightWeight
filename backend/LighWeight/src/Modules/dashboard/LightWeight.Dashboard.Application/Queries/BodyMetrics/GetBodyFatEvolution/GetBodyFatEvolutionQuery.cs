using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.BodyMetrics.GetBodyFatEvolution;

/// <summary>Every direct or estimated body fat measurement of the user, from the oldest</summary>
public sealed record GetBodyFatEvolutionQuery(Guid UserId) : IQuery<List<BodyFatPoint>>;

/// <summary>
/// Direct or estimated body fat percentage (%) tagged with its source (PhotoAi, Bioimpedance, Dexa, Manual),
/// optional estimated range (min/max), reliability score (0..100) and notes
/// </summary>
public sealed record BodyFatPoint
(
    DateTime MeasuredAt,
    decimal Percentage,
    string Source,
    decimal? MinPercentage,
    decimal? MaxPercentage,
    int? ReliabilityScore,
    string? Notes
);
