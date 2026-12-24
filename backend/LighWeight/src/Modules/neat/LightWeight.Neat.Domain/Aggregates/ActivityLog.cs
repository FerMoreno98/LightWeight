using LightWeight.Neat.Domain.Events;
using LightWeight.Neat.Domain.Exceptions;
using LightWeight.shared.BuildingBlocks;

namespace LightWeight.Neat.Domain.Aggregates;

/// <summary>How many times the user has done an activity in a day. There is one per template and day</summary>
/// <remarks>
/// The name, kcal and minutes are a copy of the template when the day was started, so changing the template does not
/// rewrite the past. <see cref="Date"/> is a calendar day of the user (Europe/Madrid), without time
/// </remarks>
public sealed class ActivityLog : AggregateRoot<Guid>
{
    private ActivityLog(Guid id, Guid userId, Guid templateId, string name) : base(id)
    {
        UserId = userId;
        TemplateId = templateId;
        Name = name;
    }

    public Guid UserId { get; private set; }
    public Guid TemplateId { get; private set; }
    public DateOnly Date { get; private set; }
    public string Name { get; private set; }
    /// <summary>Times it was done that day, at least one</summary>
    public int Times { get; private set; }
    public int CaloriesPerTime { get; private set; }
    public int? MinutesPerTime { get; private set; }
    public int TotalCalories => Times * CaloriesPerTime;

    /// <summary>Logs the first time of the day</summary>
    /// <param name="template">Activity done</param>
    /// <param name="today">Current calendar day of the user (Europe/Madrid)</param>
    public static ActivityLog Start(ActivityTemplate template, DateOnly today)
    {
        if (template.IsDeleted)
            throw new ActivityTemplateDeletedDomainException();
        var log = new ActivityLog(Guid.CreateVersion7(), template.UserId, template.Id, template.Name)
        {
            Date = today,
            Times = 1,
            CaloriesPerTime = template.CaloriesPerTime,
            MinutesPerTime = template.MinutesPerTime
        };
        log.RaiseRecorded();
        return log;
    }

    public void AddOne()
    {
        ActivityLimits.EnsureTimes(Times + 1);
        Times++;
        RaiseRecorded();
    }

    /// <summary>Takes one time back</summary>
    /// <returns>Whether it was the last one: the log is deleted and the repository must remove it</returns>
    public bool RemoveOne()
    {
        if (Times == 1)
        {
            Delete();
            return true;
        }
        Times--;
        RaiseRecorded();
        return false;
    }

    /// <summary>Replaces the values from the history. Nothing is raised if they are the same</summary>
    /// <param name="today">Current calendar day of the user (Europe/Madrid): <paramref name="date"/> cannot be after it</param>
    public void Correct(DateOnly date, int times, int caloriesPerTime, DateOnly today)
    {
        if (date > today)
            throw new ActivityInTheFutureDomainException(date);
        ActivityLimits.EnsureTimes(times);
        ActivityLimits.EnsureCalories(caloriesPerTime);
        if ((date, times, caloriesPerTime) == (Date, Times, CaloriesPerTime))
            return;

        Date = date;
        Times = times;
        CaloriesPerTime = caloriesPerTime;
        RaiseRecorded();
    }

    /// <summary>Records that the log is deleted. The repository removes it when saving</summary>
    public void Delete() => RaiseDomainEvent(new ActivityDeletedDomainEvent(Id, UserId, Date));

    public ActivitySnapshot ToSnapshot() => new(Id, UserId, Date, Name, Times, CaloriesPerTime, MinutesPerTime);

    private void RaiseRecorded() => RaiseDomainEvent(new ActivityRecordedDomainEvent(ToSnapshot()));
}
