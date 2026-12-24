using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Neat.Application.Queries.GetActivityTemplates;

public sealed class GetActivityTemplatesQueryHandler : IQueryHandler<GetActivityTemplatesQuery, List<ActivityTemplateResponse>>
{
    private readonly IActivityTemplateRepository _templates;
    private readonly IActivityLogRepository _logs;
    private readonly IClock _clock;

    public GetActivityTemplatesQueryHandler(IActivityTemplateRepository templates, IActivityLogRepository logs, IClock clock)
    {
        _templates = templates;
        _logs = logs;
        _clock = clock;
    }

    public async Task<List<ActivityTemplateResponse>> HandleAsync(GetActivityTemplatesQuery query, CancellationToken ct = default)
    {
        var templates = await _templates.GetOfAUserAsync(query.UserId, ct);
        var today = (await _logs.GetOfADayAsync(query.UserId, UserCalendar.Today(_clock.UtcNow), ct)).ToDictionary(l => l.TemplateId);

        return templates
            .Select(t =>
            {
                ActivityLog? log = today.GetValueOrDefault(t.Id);
                return new ActivityTemplateResponse(
                    t.Id, t.Name, t.CaloriesPerTime, t.MinutesPerTime, t.Description, log?.Times ?? 0, log?.TotalCalories ?? 0);
            })
            .ToList();
    }
}
