using LightWeight.Dashboard.Application.Calculations.Neat;
using LightWeight.Dashboard.Application.Projections.Neat;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Neat.GetActivityEvolution;

/// <summary>Week by week of the logged activities (only the weeks with some)</summary>
public sealed record GetActivityEvolutionQuery(Guid UserId) : IQuery<List<ActivityWeek>>;

public sealed class GetActivityEvolutionQueryHandler : IQueryHandler<GetActivityEvolutionQuery, List<ActivityWeek>>
{
    private readonly IActivityProjectionStore _activity;

    public GetActivityEvolutionQueryHandler(IActivityProjectionStore activity)
        => _activity = activity;

    public async Task<List<ActivityWeek>> HandleAsync(GetActivityEvolutionQuery query, CancellationToken ct = default)
    {
        // The shared mediator does not validate queries
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        return ActivityCalculations.Weeks(await _activity.GetOfAUserAsync(query.UserId, ct));
    }
}
