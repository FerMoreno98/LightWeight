using LightWeight.BodyMetrics.Domain.Enum;

namespace LightWeight.BodyMetrics.Application.AI;

/// <summary>In-memory resized image sent transiently for visual body fat estimation (never persisted)</summary>
public sealed record BodyFatEstimationPhoto(PhotoPose Pose, byte[] Content, string MediaType);

/// <summary>Optional previous check-in used to anchor relative visual changes and detect environment differences</summary>
public sealed record PreviousBodyFatContext(
    DateOnly Date,
    decimal? Percentage,
    decimal? WeightKg,
    List<BodyFatEstimationPhoto> Photos);

public sealed record BodyFatVisionEstimationRequest(
    Sex Sex,
    DateOnly CheckInDate,
    decimal? CurrentWeightKg,
    List<BodyFatEstimationPhoto> CurrentPhotos,
    PreviousBodyFatContext? PreviousCheckIn);

public sealed record BodyFatVisionEstimationResult(
    bool Estimable,
    decimal? EstimatedPercentage,
    decimal? MinPercentage,
    decimal? MaxPercentage,
    int? ReliabilityScore,
    string? Explanation,
    string? ComparisonNotes,
    List<string> QualityIssues,
    string? RejectionReason,
    int? InputTokens,
    int? OutputTokens);

/// <summary>Provider-agnostic contract for estimating body fat % from progress photos</summary>
public interface IBodyFatVisionEstimator
{
    bool IsConfigured { get; }
    string ModelName { get; }
    Task<BodyFatVisionEstimationResult> EstimateAsync(BodyFatVisionEstimationRequest request, CancellationToken ct = default);
}
