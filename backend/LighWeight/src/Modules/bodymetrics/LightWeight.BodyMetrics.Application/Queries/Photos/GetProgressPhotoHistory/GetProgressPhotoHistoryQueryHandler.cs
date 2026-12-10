using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoHistory;

public sealed class GetProgressPhotoHistoryQueryHandler
    : IQueryHandler<GetProgressPhotoHistoryQuery, ProgressPhotoHistoryResponse>
{
    private readonly IProgressPhotoRepository _photos;
    private readonly IWeightMeasurementRepository _weights;

    public GetProgressPhotoHistoryQueryHandler(
        IProgressPhotoRepository photos,
        IWeightMeasurementRepository weights)
    {
        _photos = photos;
        _weights = weights;
    }

    public async Task<ProgressPhotoHistoryResponse> HandleAsync(GetProgressPhotoHistoryQuery query, CancellationToken ct = default)
    {
        // Queries bypass ValidationPipelineBehavior in the shared mediator, so normalize inputs here
        int skip = Math.Max(0, query.SkipSessions);
        int take = Math.Clamp(query.TakeSessions, 1, GetProgressPhotoHistoryQuery.MaxPageSize);

        var (photos, totalDates) = await _photos.GetPageByDatesAsync(query.UserId, skip, take, ct);
        if (photos.Count == 0)
            return new ProgressPhotoHistoryResponse([], totalDates, HasMore: false);

        List<DateOnly> pageDates = photos
            .Select(p => DateOnly.FromDateTime(p.TakenAt))
            .Distinct()
            .ToList();

        var (fromUtc, toUtc) = NearestWeightMatcher.GetWeightQueryRange(pageDates);
        List<WeightMeasurement> weights = await _weights.GetInDateRangeAsync(query.UserId, fromUtc, toUtc, ct);

        List<PhotoCheckInResponse> sessions = NearestWeightMatcher.GroupByCheckIn(photos, weights);
        bool hasMore = skip + sessions.Count < totalDates;

        return new ProgressPhotoHistoryResponse(sessions, totalDates, hasMore);
    }
}
