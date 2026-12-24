using LightWeight.Dashboard.Application.Calculations.Neat;
using LightWeight.Dashboard.Application.Projectors.Neat;
using LightWeight.Dashboard.Application.Queries.Neat.GetActivityEvolution;
using LightWeight.Dashboard.UnitTests.Fakes;
using LightWeight.shared.Contracts.Neat;

namespace LightWeight.Dashboard.UnitTests.Application;

public class ActivityTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly DateTime Now = new(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Thursday = new(2026, 12, 24);

    private readonly InMemoryActivityProjectionStore _store = new();

    [Fact]
    public async Task Projector_RecordedUpserts_AndDeletedRemovesOnlyThatUsersActivity()
    {
        var projector = new ActivityProjector(_store);
        Guid logId = Guid.CreateVersion7();

        await projector.HandleAsync(new ActivityRecordedIntegrationEvent(logId, UserId, Thursday, "Fútbol", 1, 600, 60, Now));
        await projector.HandleAsync(new ActivityRecordedIntegrationEvent(logId, UserId, Thursday.AddDays(-1), "Fútbol", 2, 500, 60, Now));

        var activity = Assert.Single(_store.Activities.Values);
        Assert.Equal((UserId, Thursday.AddDays(-1), "Fútbol", 2, 500, 60),
            (activity.UserId, activity.Date, activity.Name, activity.Times, activity.CaloriesPerTime, activity.MinutesPerTime));

        await projector.HandleAsync(new ActivityDeletedIntegrationEvent(logId, Guid.CreateVersion7(), Thursday, Now));
        Assert.Single(_store.Activities);
        await projector.HandleAsync(new ActivityDeletedIntegrationEvent(logId, UserId, Thursday, Now));
        Assert.Empty(_store.Activities);
    }

    [Fact]
    public async Task Evolution_AddsUpEachWeek_AndLeavesOutTheOnesWithoutActivity()
    {
        // Monday to Sunday. The week of the 14th has nothing: it is "no data", not 0 kcal
        _store.Add(UserId, new DateOnly(2026, 12, 7), 1, 600, "Fútbol");
        _store.Add(UserId, new DateOnly(2026, 12, 13), 2, 40);
        _store.Add(UserId, new DateOnly(2026, 12, 21), 4, 40);
        _store.Add(UserId, new DateOnly(2026, 12, 21), 1, 150, "HIIT");
        _store.Add(UserId, Thursday, 3, 40);
        _store.Add(Guid.CreateVersion7(), Thursday, 9, 900);

        List<ActivityWeek> weeks = await new GetActivityEvolutionQueryHandler(_store).HandleAsync(new GetActivityEvolutionQuery(UserId));

        Assert.Equal(
            [
                new ActivityWeek(new DateOnly(2026, 12, 7), Calories: 680, Times: 3, ActiveDays: 2),
                new ActivityWeek(new DateOnly(2026, 12, 21), Calories: 430, Times: 8, ActiveDays: 2),
            ],
            weeks);
    }

    [Fact]
    public async Task Evolution_WithoutUser_Throws()
        => await Assert.ThrowsAsync<ArgumentException>(
            () => new GetActivityEvolutionQueryHandler(_store).HandleAsync(new GetActivityEvolutionQuery(Guid.Empty)));
}
