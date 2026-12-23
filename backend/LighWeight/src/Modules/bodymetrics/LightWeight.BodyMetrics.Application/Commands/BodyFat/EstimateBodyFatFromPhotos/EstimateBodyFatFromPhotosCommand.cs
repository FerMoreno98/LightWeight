using LightWeight.BodyMetrics.Application.AI;
using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.EstimateBodyFatFromPhotos;

public sealed record EstimateBodyFatFromPhotosCommand(
    Guid UserId,
    Sex Sex,
    DateOnly CheckInDate,
    List<BodyFatEstimationPhoto> CurrentPhotos,
    DateOnly? PreviousCheckInDate = null,
    decimal? PreviousPercentage = null,
    List<BodyFatEstimationPhoto>? PreviousPhotos = null) : ICommand<EstimateBodyFatFromPhotosResponse>;

public sealed record EstimateBodyFatFromPhotosResponse(
    bool Estimable,
    decimal? EstimatedPercentage,
    decimal? MinPercentage,
    decimal? MaxPercentage,
    int? ReliabilityScore,
    string? Explanation,
    string? ComparisonNotes,
    List<string> QualityIssues,
    string? RejectionReason,
    int RemainingThisMonth);
