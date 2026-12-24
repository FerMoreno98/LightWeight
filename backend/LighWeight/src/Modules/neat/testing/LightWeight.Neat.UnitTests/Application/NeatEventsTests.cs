using LightWeight.Neat.Application.Events;
using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Events;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.shared.Contracts;
using LightWeight.shared.Contracts.Dashboard;
using LightWeight.shared.Contracts.Neat;
using LightWeight.shared.Messaging;
using LightWeight.shared.Types;
using NSubstitute;

namespace LightWeight.Neat.UnitTests.Application;

public class NeatEventsTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 24);
    private static readonly Guid UserId = Guid.CreateVersion7();

    private readonly IEventPublisher _publisher = Substitute.For<IEventPublisher>();

    private static ActivityLog Log(DateOnly date) => ActivityLog.Start(ActivityTemplate.Create(UserId, "Fútbol", 600, 60, null), date);

    [Fact]
    public async Task Recorded_IsPublishedWithEveryValue()
    {
        ActivityLog log = Log(Today);
        var @event = (ActivityRecordedDomainEvent)log.DomainEvents.Single();

        await new ActivityDomainEventsHandler(_publisher).HandleAsync(@event);

        await _publisher.Received(1).PublishAsync(
            new ActivityRecordedIntegrationEvent(log.Id, UserId, Today, "Fútbol", 1, 600, 60, @event.OccurredAtUtc), Arg.Any<CancellationToken>());
        Assert.Equal("neat.activity.recorded.v1", EventNames.Neat.ActivityRecorded);
    }

    [Fact]
    public async Task Deleted_IsPublished()
    {
        ActivityLog log = Log(Today);
        log.ClearDomainEvents();
        log.Delete();
        var @event = (ActivityDeletedDomainEvent)log.DomainEvents.Single();

        await new ActivityDomainEventsHandler(_publisher).HandleAsync(@event);

        await _publisher.Received(1).PublishAsync(
            new ActivityDeletedIntegrationEvent(log.Id, UserId, Today, @event.OccurredAtUtc), Arg.Any<CancellationToken>());
        Assert.Equal("neat.activity.deleted.v1", EventNames.Neat.ActivityDeleted);
    }

    [Fact]
    public async Task RebuildRequested_PublishesEveryLogAgain()
    {
        ActivityLog[] logs = [Log(Today.AddDays(-1)), Log(Today)];
        var repository = Substitute.For<IActivityLogRepository>();
        repository.GetAllOfAUserAsync(UserId, Arg.Any<CancellationToken>()).Returns([.. logs]);
        var clock = Substitute.For<IClock>();
        clock.UtcNow.Returns(Now);

        await new RebuildRequestedIntegrationEventHandler(repository, _publisher, clock)
            .HandleAsync(new RebuildRequestedIntegrationEvent(UserId, Now));

        foreach (ActivityLog log in logs)
            await _publisher.Received(1).PublishAsync(
                new ActivityRecordedIntegrationEvent(log.Id, UserId, log.Date, "Fútbol", 1, 600, 60, Now), Arg.Any<CancellationToken>());
    }
}
