using LightWeight.Neat.Domain.Repositories;
using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Queries.GetActivityHistory;

public sealed class GetActivityHistoryQueryHandler : IQueryHandler<GetActivityHistoryQuery, List<ActivityResponse>>
{
    private readonly IActivityLogRepository _logs;

    public GetActivityHistoryQueryHandler(IActivityLogRepository logs) => _logs = logs;

    public async Task<List<ActivityResponse>> HandleAsync(GetActivityHistoryQuery query, CancellationToken ct = default)
        => (await _logs.GetLatestOfAUserAsync(query.UserId, GetActivityHistoryQuery.Count, ct))
            .Select(l => new ActivityResponse(l.Id, l.Date, l.Name, l.Times, l.CaloriesPerTime, l.MinutesPerTime, l.TotalCalories))
            .ToList();
}
