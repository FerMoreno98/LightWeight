using LightWeight.Neat.Application.Commands.Activities.CorrectActivity;
using LightWeight.Neat.Application.Commands.Activities.DeleteActivity;
using LightWeight.Neat.Application.Commands.Activities.LogActivity;
using LightWeight.Neat.Application.Commands.Activities.UndoActivity;
using LightWeight.Neat.Application.Exceptions;
using LightWeight.Neat.Application.Queries.GetActivityHistory;
using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Events;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.Neat.Domain.Uow;
using LightWeight.shared.Types;
using NSubstitute;

namespace LightWeight.Neat.UnitTests.Application;

public class ActivityLogUseCasesTests
{
    private static readonly DateOnly Today = new(2026, 12, 24);

    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly IActivityTemplateRepository _templates = Substitute.For<IActivityTemplateRepository>();
    private readonly IActivityLogRepository _logs = Substitute.For<IActivityLogRepository>();
    private readonly INeatUnitOfWork _uow = Substitute.For<INeatUnitOfWork>();
    private readonly IClock _clock = Substitute.For<IClock>();

    public ActivityLogUseCasesTests() => _clock.UtcNow.Returns(new DateTime(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc));

    private ActivityTemplate Template(Guid? userId = null)
    {
        ActivityTemplate template = ActivityTemplate.Create(userId ?? _userId, "Protocolo teletrabajo", 40, 5, null);
        _templates.GetByIdAsync(template.Id, Arg.Any<CancellationToken>()).Returns(template);
        return template;
    }

    /// <summary>A saved log, found by its id and by its template and day</summary>
    private ActivityLog Logged(ActivityTemplate template, DateOnly date)
    {
        ActivityLog log = ActivityLog.Start(template, date);
        log.ClearDomainEvents();
        _logs.GetByIdAsync(log.Id, Arg.Any<CancellationToken>()).Returns(log);
        _logs.GetOfATemplateAsync(template.Id, date, Arg.Any<CancellationToken>()).Returns(log);
        return log;
    }

    private LogActivityCommandHandler LogHandler() => new(_templates, _logs, _uow, _clock);
    private UndoActivityCommandHandler UndoHandler() => new(_logs, _uow, _clock);
    private CorrectActivityCommandHandler CorrectHandler() => new(_logs, _uow, _clock);
    private DeleteActivityCommandHandler DeleteHandler() => new(_logs, _uow);

    // ---------------------------------------------------------------- +1

    [Fact]
    public async Task Log_TheFirstTimeOfTheDay_StartsTheLogOfToday()
    {
        ActivityTemplate template = Template();

        int times = await LogHandler().HandleAsync(new LogActivityCommand(template.Id, _userId));

        Assert.Equal(1, times);
        await _logs.Received(1).AddAsync(
            Arg.Is<ActivityLog>(l => l.TemplateId == template.Id && l.Date == Today && l.Times == 1), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Log_AgainTheSameDay_AddsToTheSameLog()
    {
        ActivityTemplate template = Template();
        ActivityLog log = Logged(template, Today);

        int times = await LogHandler().HandleAsync(new LogActivityCommand(template.Id, _userId));

        Assert.Equal(2, times);
        Assert.Equal(2, log.Times);
        await _logs.DidNotReceive().AddAsync(Arg.Any<ActivityLog>(), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(22, 59, 24)] // 23:59 in Madrid
    [InlineData(23, 30, 25)] // 00:30 of the next day in Madrid, still the 24th in UTC
    public async Task Log_TheDayIsTheOneInMadrid(int hour, int minute, int expectedDay)
    {
        _clock.UtcNow.Returns(new DateTime(2026, 12, 24, hour, minute, 0, DateTimeKind.Utc));
        ActivityTemplate template = Template();

        await LogHandler().HandleAsync(new LogActivityCommand(template.Id, _userId));

        await _logs.Received(1).AddAsync(
            Arg.Is<ActivityLog>(l => l.Date == new DateOnly(2026, 12, expectedDay)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Log_MissingTemplateOrOfAnotherUser_Throws()
    {
        ActivityTemplate foreign = Template(Guid.CreateVersion7());

        await Assert.ThrowsAsync<ActivityTemplateNotFoundApplicationException>(
            () => LogHandler().HandleAsync(new LogActivityCommand(Guid.CreateVersion7(), _userId)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => LogHandler().HandleAsync(new LogActivityCommand(foreign.Id, _userId)));
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---------------------------------------------------------------- -1

    [Fact]
    public async Task Undo_WithMoreThanOne_KeepsTheLog()
    {
        ActivityTemplate template = Template();
        ActivityLog log = Logged(template, Today);
        log.AddOne();

        int times = await UndoHandler().HandleAsync(new UndoActivityCommand(template.Id, _userId));

        Assert.Equal(1, times);
        _logs.DidNotReceive().Remove(Arg.Any<ActivityLog>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Undo_TheLastOne_RemovesTheLog()
    {
        ActivityTemplate template = Template();
        ActivityLog log = Logged(template, Today);

        int times = await UndoHandler().HandleAsync(new UndoActivityCommand(template.Id, _userId));

        Assert.Equal(0, times);
        _logs.Received(1).Remove(log);
        Assert.IsType<ActivityDeletedDomainEvent>(Assert.Single(log.DomainEvents));
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Undo_NothingTodayOrOfAnotherUser_Throws()
    {
        ActivityTemplate onlyYesterday = Template();
        Logged(onlyYesterday, Today.AddDays(-1));
        ActivityTemplate foreign = Template(Guid.CreateVersion7());
        Logged(foreign, Today);

        await Assert.ThrowsAsync<ActivityNotFoundApplicationException>(
            () => UndoHandler().HandleAsync(new UndoActivityCommand(onlyYesterday.Id, _userId)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => UndoHandler().HandleAsync(new UndoActivityCommand(foreign.Id, _userId)));
    }

    // ---------------------------------------------------------------- Correct

    [Fact]
    public async Task Correct_MovesAForgottenDay()
    {
        ActivityLog log = Logged(Template(), Today);

        await CorrectHandler().HandleAsync(new CorrectActivityCommand(log.Id, _userId, Today.AddDays(-1), 3, 45));

        Assert.Equal((Today.AddDays(-1), 3, 45), (log.Date, log.Times, log.CaloriesPerTime));
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Correct_KeepingTheDay_DoesNotCollideWithItself()
    {
        ActivityLog log = Logged(Template(), Today);

        await CorrectHandler().HandleAsync(new CorrectActivityCommand(log.Id, _userId, Today, 5, 40));

        Assert.Equal(5, log.Times);
    }

    [Fact]
    public async Task Correct_ToADayWithTheSameActivity_ThrowsConflict()
    {
        ActivityTemplate template = Template();
        Logged(template, Today.AddDays(-1));
        ActivityLog log = Logged(template, Today);

        await Assert.ThrowsAsync<ActivityAlreadyLoggedApplicationException>(
            () => CorrectHandler().HandleAsync(new CorrectActivityCommand(log.Id, _userId, Today.AddDays(-1), 1, 40)));
        Assert.Equal(Today, log.Date);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Correct_MissingOrOfAnotherUser_Throws()
    {
        ActivityLog foreign = Logged(Template(Guid.CreateVersion7()), Today);

        await Assert.ThrowsAsync<ActivityNotFoundApplicationException>(
            () => CorrectHandler().HandleAsync(new CorrectActivityCommand(Guid.CreateVersion7(), _userId, Today, 1, 40)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => CorrectHandler().HandleAsync(new CorrectActivityCommand(foreign.Id, _userId, Today, 2, 40)));
        Assert.Equal(1, foreign.Times);
    }

    // ---------------------------------------------------------------- Delete

    [Fact]
    public async Task Delete_RemovesTheLogAndRaisesDeleted()
    {
        ActivityLog log = Logged(Template(), Today);

        await DeleteHandler().HandleAsync(new DeleteActivityCommand(log.Id, _userId));

        _logs.Received(1).Remove(log);
        Assert.IsType<ActivityDeletedDomainEvent>(Assert.Single(log.DomainEvents));
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_MissingOrOfAnotherUser_Throws()
    {
        ActivityLog foreign = Logged(Template(Guid.CreateVersion7()), Today);

        await Assert.ThrowsAsync<ActivityNotFoundApplicationException>(
            () => DeleteHandler().HandleAsync(new DeleteActivityCommand(Guid.CreateVersion7(), _userId)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => DeleteHandler().HandleAsync(new DeleteActivityCommand(foreign.Id, _userId)));
        _logs.DidNotReceive().Remove(Arg.Any<ActivityLog>());
    }

    // ---------------------------------------------------------------- History

    [Fact]
    public async Task History_ReturnsTheLatestWithTheirTotal()
    {
        ActivityLog log = Logged(Template(), Today);
        log.AddOne();
        _logs.GetLatestOfAUserAsync(_userId, GetActivityHistoryQuery.Count, Arg.Any<CancellationToken>()).Returns([log]);

        List<ActivityResponse> history = await new GetActivityHistoryQueryHandler(_logs).HandleAsync(new GetActivityHistoryQuery(_userId));

        Assert.Equal(new ActivityResponse(log.Id, Today, "Protocolo teletrabajo", 2, 40, 5, 80), Assert.Single(history));
    }
}
