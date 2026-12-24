using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Events;
using LightWeight.Neat.Domain.Exceptions;

namespace LightWeight.Neat.UnitTests.Domain;

public class ActivityLogTests
{
    private static readonly DateOnly Today = new(2026, 12, 24);
    private static readonly Guid UserId = Guid.CreateVersion7();

    private static ActivityTemplate Protocol() => ActivityTemplate.Create(UserId, "Protocolo teletrabajo", 40, 5, null);

    /// <summary>A log already saved: its events have been dispatched</summary>
    private static ActivityLog Saved(int times = 1)
    {
        ActivityLog log = ActivityLog.Start(Protocol(), Today);
        for (int i = 1; i < times; i++)
            log.AddOne();
        log.ClearDomainEvents();
        return log;
    }

    // ---------------------------------------------------------------- Start

    [Fact]
    public void Start_IsOneTimeWithACopyOfTheTemplate_AndRaisesRecorded()
    {
        ActivityTemplate template = Protocol();

        ActivityLog log = ActivityLog.Start(template, Today);

        Assert.Equal(template.Id, log.TemplateId);
        Assert.Equal(UserId, log.UserId);
        Assert.Equal(Today, log.Date);
        Assert.Equal("Protocolo teletrabajo", log.Name);
        Assert.Equal(1, log.Times);
        Assert.Equal(40, log.CaloriesPerTime);
        Assert.Equal(5, log.MinutesPerTime);
        var @event = Assert.IsType<ActivityRecordedDomainEvent>(Assert.Single(log.DomainEvents));
        Assert.Equal(new ActivitySnapshot(log.Id, UserId, Today, "Protocolo teletrabajo", 1, 40, 5), @event.Activity);
    }

    [Fact]
    public void ChangingTheTemplate_DoesNotChangeWhatWasLogged()
    {
        ActivityTemplate template = Protocol();
        ActivityLog log = ActivityLog.Start(template, Today);

        template.Update("HIIT", 200, null, null);
        log.AddOne();

        Assert.Equal("Protocolo teletrabajo", log.Name);
        Assert.Equal(80, log.TotalCalories);
    }

    [Fact]
    public void Start_WithADeletedTemplate_Throws()
    {
        ActivityTemplate template = Protocol();
        template.Delete(new DateTime(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc));

        Assert.Throws<ActivityTemplateDeletedDomainException>(() => ActivityLog.Start(template, Today));
    }

    // ---------------------------------------------------------------- +1 / -1

    [Fact]
    public void AddOne_AddsATimeAndItsCalories_AndRaisesRecordedWithTheNewTotal()
    {
        ActivityLog log = Saved(times: 3);

        log.AddOne();

        Assert.Equal(4, log.Times);
        Assert.Equal(160, log.TotalCalories);
        Assert.Equal(4, Assert.IsType<ActivityRecordedDomainEvent>(Assert.Single(log.DomainEvents)).Activity.Times);
    }

    [Fact]
    public void AddOne_OverTheMaximum_Throws()
    {
        ActivityLog log = Saved(ActivityLimits.MaxTimes);

        Assert.Throws<InvalidActivityTimesDomainException>(log.AddOne);
        Assert.Equal(ActivityLimits.MaxTimes, log.Times);
    }

    [Fact]
    public void RemoveOne_WithMoreThanOne_KeepsTheLog()
    {
        ActivityLog log = Saved(times: 2);

        bool empty = log.RemoveOne();

        Assert.False(empty);
        Assert.Equal(1, log.Times);
        Assert.Equal(1, Assert.IsType<ActivityRecordedDomainEvent>(Assert.Single(log.DomainEvents)).Activity.Times);
    }

    [Fact]
    public void RemoveOne_WithTheLastOne_DeletesTheLog()
    {
        ActivityLog log = Saved();

        bool empty = log.RemoveOne();

        Assert.True(empty);
        var @event = Assert.IsType<ActivityDeletedDomainEvent>(Assert.Single(log.DomainEvents));
        Assert.Equal((log.Id, UserId, Today), (@event.ActivityLogId, @event.UserId, @event.Date));
    }

    // ---------------------------------------------------------------- Correct

    [Fact]
    public void Correct_ReplacesDateTimesAndCalories_AndRaisesRecorded()
    {
        ActivityLog log = Saved();

        log.Correct(Today.AddDays(-1), 4, 50, Today);

        Assert.Equal(Today.AddDays(-1), log.Date);
        Assert.Equal(200, log.TotalCalories);
        var @event = Assert.IsType<ActivityRecordedDomainEvent>(Assert.Single(log.DomainEvents));
        Assert.Equal((Today.AddDays(-1), 4, 50), (@event.Activity.Date, @event.Activity.Times, @event.Activity.CaloriesPerTime));
    }

    [Fact]
    public void Correct_WithTheSameValues_RaisesNothing()
    {
        ActivityLog log = Saved();

        log.Correct(Today, 1, 40, Today);

        Assert.Empty(log.DomainEvents);
    }

    [Fact]
    public void Correct_ToAFutureDay_Throws()
        => Assert.Throws<ActivityInTheFutureDomainException>(() => Saved().Correct(Today.AddDays(1), 1, 40, Today));

    [Theory]
    [InlineData(0)]
    [InlineData(ActivityLimits.MaxTimes + 1)]
    public void Correct_WithTimesOutOfRange_Throws(int times)
        => Assert.Throws<InvalidActivityTimesDomainException>(() => Saved().Correct(Today, times, 40, Today));

    [Fact]
    public void Correct_WithCaloriesOutOfRange_ChangesNothing()
    {
        ActivityLog log = Saved();

        Assert.Throws<InvalidActivityCaloriesDomainException>(() => log.Correct(Today.AddDays(-1), 3, 0, Today));

        Assert.Equal((Today, 1, 40), (log.Date, log.Times, log.CaloriesPerTime));
    }
}
