using LightWeight.BodyMetrics.Domain.Enum;

namespace LightWeight.BodyMetrics.Application.Queries.Photos;

/// <summary>Closest body weight measurement found within the ±7-day window of a photo check-in</summary>
public sealed record NearestWeightResponse(decimal Weight, DateTime MeasuredAt, bool IsExactDay);

/// <summary>Metadata of a single progress photo inside a daily check-in</summary>
public sealed record PhotoItemResponse(
    Guid Id,
    DateTime TakenAt,
    PhotoPose Pose,
    int ThumbSize,
    int ViewSize,
    DateTime UploadedAt);

/// <summary>Daily grouping of progress photos (1 to 3 poses) with its optional nearest body weight</summary>
public sealed record PhotoCheckInResponse(
    DateOnly Date,
    List<PhotoItemResponse> Photos,
    NearestWeightResponse? NearestWeight);
