using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoCheckIns;

public sealed class GetProgressPhotoCheckInsQueryHandler
    : IQueryHandler<GetProgressPhotoCheckInsQuery, List<PhotoCheckInResponse>>
{
    private readonly IProgressPhotoRepository _photos;
    private readonly IWeightMeasurementRepository _weights;

    public GetProgressPhotoCheckInsQueryHandler(
        IProgressPhotoRepository photos,
        IWeightMeasurementRepository weights)
    {
        _photos = photos;
        _weights = weights;
    }

    public async Task<List<PhotoCheckInResponse>> HandleAsync(GetProgressPhotoCheckInsQuery query, CancellationToken ct = default)
    {
        List<ProgressPhoto> photos = await _photos.GetAllOfUserAsync(query.UserId, ct);
        if (photos.Count == 0)
            return [];

        List<DateOnly> dates = photos
            .Select(p => DateOnly.FromDateTime(p.TakenAt))
            .Distinct()
            .ToList();

        var (fromUtc, toUtc) = NearestWeightMatcher.GetWeightQueryRange(dates);
        List<WeightMeasurement> weights = await _weights.GetInDateRangeAsync(query.UserId, fromUtc, toUtc, ct);

        return NearestWeightMatcher.GroupByCheckIn(photos, weights);
    }
}
