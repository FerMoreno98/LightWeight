using LightWeight.Dashboard.Application.Projections.BodyMetrics;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.BodyMetrics.GetBodyFatEvolution;

public sealed class GetBodyFatEvolutionQueryHandler : IQueryHandler<GetBodyFatEvolutionQuery, List<BodyFatPoint>>
{
    private readonly IBodyMetricsProjectionStore _store;

    public GetBodyFatEvolutionQueryHandler(IBodyMetricsProjectionStore store)
        => _store = store;

    public async Task<List<BodyFatPoint>> HandleAsync(GetBodyFatEvolutionQuery query, CancellationToken ct = default)
    {
        // The shared mediator does not validate queries
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        List<BodyFatProjection> entries = await _store.GetBodyFatAsync(query.UserId, ct);
        return entries
            .Select(b => new BodyFatPoint(b.MeasuredAt, b.Percentage, b.Source, b.MinPercentage, b.MaxPercentage, b.ReliabilityScore, b.Notes))
            .ToList();
    }
}
