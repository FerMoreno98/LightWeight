using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatHistory;

public sealed class GetBodyFatHistoryQueryHandler : IQueryHandler<GetBodyFatHistoryQuery, List<BodyFatResponse>>
{
    private readonly IBodyFatMeasurementRepository _repository;

    public GetBodyFatHistoryQueryHandler(IBodyFatMeasurementRepository repository)
    {
        _repository = repository;
    }

    public async Task<List<BodyFatResponse>> HandleAsync(GetBodyFatHistoryQuery query, CancellationToken ct = default)
    {
        // The repository returns them from the most recent
        var measurements = await _repository.GetLatestOfAUserAsync(query.UserId, GetBodyFatHistoryQuery.Count);
        return measurements
            .Select(m => new BodyFatResponse
            (
                m.Id,
                m.MeasuredAt,
                m.Percentage,
                m.Source,
                m.MinPercentage,
                m.MaxPercentage,
                m.ReliabilityScore,
                m.Notes
            ))
            .ToList();
    }
}
