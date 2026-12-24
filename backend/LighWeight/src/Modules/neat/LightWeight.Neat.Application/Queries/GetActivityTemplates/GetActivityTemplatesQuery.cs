using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Queries.GetActivityTemplates;

/// <summary>The activities of the user, by name, with what has been done of each one today</summary>
public sealed record GetActivityTemplatesQuery(Guid UserId) : IQuery<ActivityTemplatesResponse>;

/// <param name="CaloriesToday">kcal of everything logged today, also of the activities deleted afterwards</param>
public sealed record ActivityTemplatesResponse(int CaloriesToday, List<ActivityTemplateResponse> Templates);

/// <param name="TimesToday">Times done today (Europe/Madrid); 0 if none</param>
/// <param name="CaloriesToday">kcal of those times, with the kcal they were logged with</param>
public sealed record ActivityTemplateResponse
(
    Guid Id,
    string Name,
    int CaloriesPerTime,
    int? MinutesPerTime,
    string? Description,
    int TimesToday,
    int CaloriesToday
);
