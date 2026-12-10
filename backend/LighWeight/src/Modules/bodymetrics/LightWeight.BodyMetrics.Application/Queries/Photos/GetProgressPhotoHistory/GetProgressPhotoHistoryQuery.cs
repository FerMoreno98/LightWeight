using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoHistory;

/// <summary>
/// Paginated history of progress photo check-ins (grouped by UTC calendar date, 10 sessions per page by default)
/// with the closest body weight measurement (±7 days) resolved for each date.
/// </summary>
public sealed record GetProgressPhotoHistoryQuery(
    Guid UserId,
    int SkipSessions = 0,
    int TakeSessions = GetProgressPhotoHistoryQuery.DefaultPageSize) : IQuery<ProgressPhotoHistoryResponse>
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 50;
}

public sealed record ProgressPhotoHistoryResponse(
    List<PhotoCheckInResponse> Sessions,
    int TotalSessions,
    bool HasMore);
