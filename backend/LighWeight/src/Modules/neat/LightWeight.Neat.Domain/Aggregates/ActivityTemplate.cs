using LightWeight.Neat.Domain.Exceptions;
using LightWeight.shared.BuildingBlocks;

namespace LightWeight.Neat.Domain.Aggregates;

/// <summary>An activity the user does now and then (football, a protocol while teleworking...), to log it with one tap</summary>
/// <remarks>
/// The kcal are typed by the user and approximate. Soft deleted: the days already logged keep pointing to it.
/// It raises no events: the other modules only need what was done, not the template
/// </remarks>
public sealed class ActivityTemplate : AggregateRoot<Guid>
{
    private ActivityTemplate(Guid id, Guid userId, string name) : base(id)
    {
        UserId = userId;
        Name = name;
    }

    public Guid UserId { get; private set; }
    public string Name { get; private set; }
    /// <summary>Approximate kcal of doing it once</summary>
    public int CaloriesPerTime { get; private set; }
    /// <summary>Approximate minutes of doing it once (null: not given)</summary>
    public int? MinutesPerTime { get; private set; }
    /// <summary>What it consists of, e.g. "20 flexiones, 20 sentadillas"</summary>
    public string? Description { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }

    public static ActivityTemplate Create(Guid userId, string name, int caloriesPerTime, int? minutesPerTime, string? description)
    {
        if (userId == Guid.Empty)
            throw new UserIdEmptyDomainException();
        var template = new ActivityTemplate(Guid.CreateVersion7(), userId, string.Empty);
        template.SetValues(name, caloriesPerTime, minutesPerTime, description);
        return template;
    }

    /// <summary>Replaces every value. The days already logged keep the ones they were logged with</summary>
    public void Update(string name, int caloriesPerTime, int? minutesPerTime, string? description)
    {
        if (IsDeleted)
            throw new ActivityTemplateDeletedDomainException();
        SetValues(name, caloriesPerTime, minutesPerTime, description);
    }

    public void Delete(DateTime now)
    {
        if (IsDeleted)
            return;
        IsDeleted = true;
        DeletedAt = now;
    }

    private void SetValues(string name, int caloriesPerTime, int? minutesPerTime, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ActivityNameEmptyDomainException();
        ActivityLimits.EnsureCalories(caloriesPerTime);
        ActivityLimits.EnsureMinutes(minutesPerTime);

        Name = name.Trim();
        CaloriesPerTime = caloriesPerTime;
        MinutesPerTime = minutesPerTime;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }
}
