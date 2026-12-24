using LightWeight.Neat.Application.Commands.Templates.CreateActivityTemplate;
using LightWeight.Neat.Application.Commands.Templates.DeleteActivityTemplate;
using LightWeight.Neat.Application.Commands.Templates.UpdateActivityTemplate;
using LightWeight.Neat.Application.Exceptions;
using LightWeight.Neat.Application.Queries.GetActivityTemplates;
using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.Neat.Domain.Uow;
using LightWeight.shared.Types;
using NSubstitute;

namespace LightWeight.Neat.UnitTests.Application;

public class ActivityTemplateUseCasesTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 24);

    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly IActivityTemplateRepository _templates = Substitute.For<IActivityTemplateRepository>();
    private readonly IActivityLogRepository _logs = Substitute.For<IActivityLogRepository>();
    private readonly INeatUnitOfWork _uow = Substitute.For<INeatUnitOfWork>();
    private readonly IClock _clock = Substitute.For<IClock>();

    public ActivityTemplateUseCasesTests() => _clock.UtcNow.Returns(Now);

    private ActivityTemplate Existing(string name = "Fútbol", Guid? userId = null)
    {
        ActivityTemplate template = ActivityTemplate.Create(userId ?? _userId, name, 600, 60, null);
        _templates.GetByIdAsync(template.Id, Arg.Any<CancellationToken>()).Returns(template);
        return template;
    }

    // ---------------------------------------------------------------- Create

    [Fact]
    public async Task Create_WithAFreeName_AddsAndSaves()
    {
        var handler = new CreateActivityTemplateCommandHandler(_templates, _uow);

        Guid id = await handler.HandleAsync(new CreateActivityTemplateCommand(_userId, " Fútbol ", 600, 60, null));

        await _templates.Received(1).AddAsync(
            Arg.Is<ActivityTemplate>(t => t.Id == id && t.UserId == _userId && t.Name == "Fútbol" && t.CaloriesPerTime == 600),
            Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_WithARepeatedName_ThrowsConflict()
    {
        _templates.ExistsActiveByNameAsync(_userId, "Fútbol", null, Arg.Any<CancellationToken>()).Returns(true);
        var handler = new CreateActivityTemplateCommandHandler(_templates, _uow);

        await Assert.ThrowsAsync<ActivityTemplateAlreadyExistsApplicationException>(
            () => handler.HandleAsync(new CreateActivityTemplateCommand(_userId, " Fútbol ", 600, 60, null)));
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void CreateValidator_LimitsTheTexts()
    {
        var validator = new CreateActivityTemplateCommandValidator();

        Assert.True(validator.Validate(new CreateActivityTemplateCommand(_userId, "Fútbol", 600, null, null)).IsValid);
        Assert.False(validator.Validate(new CreateActivityTemplateCommand(_userId, "  ", 600, null, null)).IsValid);
        Assert.False(validator.Validate(new CreateActivityTemplateCommand(_userId, new string('a', 101), 600, null, null)).IsValid);
        Assert.False(validator.Validate(new CreateActivityTemplateCommand(_userId, "Fútbol", 600, null, new string('a', 301))).IsValid);
        Assert.False(validator.Validate(new CreateActivityTemplateCommand(Guid.Empty, "Fútbol", 600, null, null)).IsValid);
    }

    // ---------------------------------------------------------------- Update

    [Fact]
    public async Task Update_ChangesAndSaves()
    {
        ActivityTemplate template = Existing();
        var handler = new UpdateActivityTemplateCommandHandler(_templates, _uow);

        await handler.HandleAsync(new UpdateActivityTemplateCommand(template.Id, _userId, "Fútbol 7", 500, 50, "Los jueves"));

        Assert.Equal(("Fútbol 7", 500, 50, "Los jueves"), (template.Name, template.CaloriesPerTime, template.MinutesPerTime, template.Description));
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_ToTheNameOfAnotherTemplate_ThrowsConflict()
    {
        ActivityTemplate template = Existing();
        _templates.ExistsActiveByNameAsync(_userId, "HIIT", template.Id, Arg.Any<CancellationToken>()).Returns(true);
        var handler = new UpdateActivityTemplateCommandHandler(_templates, _uow);

        await Assert.ThrowsAsync<ActivityTemplateAlreadyExistsApplicationException>(
            () => handler.HandleAsync(new UpdateActivityTemplateCommand(template.Id, _userId, "HIIT", 500, null, null)));
        Assert.Equal("Fútbol", template.Name);
    }

    [Fact]
    public async Task Update_MissingOrOfAnotherUser_Throws()
    {
        ActivityTemplate foreign = Existing(userId: Guid.CreateVersion7());
        var handler = new UpdateActivityTemplateCommandHandler(_templates, _uow);

        await Assert.ThrowsAsync<ActivityTemplateNotFoundApplicationException>(
            () => handler.HandleAsync(new UpdateActivityTemplateCommand(Guid.CreateVersion7(), _userId, "HIIT", 500, null, null)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => handler.HandleAsync(new UpdateActivityTemplateCommand(foreign.Id, _userId, "HIIT", 500, null, null)));
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---------------------------------------------------------------- Delete

    [Fact]
    public async Task Delete_IsSoft()
    {
        ActivityTemplate template = Existing();
        var handler = new DeleteActivityTemplateCommandHandler(_templates, _uow, _clock);

        await handler.HandleAsync(new DeleteActivityTemplateCommand(template.Id, _userId));

        Assert.True(template.IsDeleted);
        Assert.Equal(Now, template.DeletedAt);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_MissingOrOfAnotherUser_Throws()
    {
        ActivityTemplate foreign = Existing(userId: Guid.CreateVersion7());
        var handler = new DeleteActivityTemplateCommandHandler(_templates, _uow, _clock);

        await Assert.ThrowsAsync<ActivityTemplateNotFoundApplicationException>(
            () => handler.HandleAsync(new DeleteActivityTemplateCommand(Guid.CreateVersion7(), _userId)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => handler.HandleAsync(new DeleteActivityTemplateCommand(foreign.Id, _userId)));
        Assert.False(foreign.IsDeleted);
    }

    // ---------------------------------------------------------------- List

    [Fact]
    public async Task List_CarriesTheTimesDoneToday()
    {
        ActivityTemplate football = Existing();
        ActivityTemplate protocol = Existing("Protocolo teletrabajo");
        ActivityLog log = ActivityLog.Start(protocol, Today);
        log.AddOne();
        _templates.GetOfAUserAsync(_userId, Arg.Any<CancellationToken>()).Returns([football, protocol]);
        _logs.GetOfADayAsync(_userId, Today, Arg.Any<CancellationToken>()).Returns([log]);
        var handler = new GetActivityTemplatesQueryHandler(_templates, _logs, _clock);

        ActivityTemplatesResponse result = await handler.HandleAsync(new GetActivityTemplatesQuery(_userId));

        Assert.Equal([("Fútbol", 0, 0), ("Protocolo teletrabajo", 2, 1200)],
            result.Templates.Select(t => (t.Name, t.TimesToday, t.CaloriesToday)));
        Assert.Equal(1200, result.CaloriesToday);
    }

    [Fact]
    public async Task List_CountsTodaysCaloriesOfADeletedTemplate()
    {
        ActivityTemplate football = Existing();
        ActivityTemplate deleted = Existing("Paseo");
        _templates.GetOfAUserAsync(_userId, Arg.Any<CancellationToken>()).Returns([football]);
        _logs.GetOfADayAsync(_userId, Today, Arg.Any<CancellationToken>())
            .Returns([ActivityLog.Start(football, Today), ActivityLog.Start(deleted, Today)]);
        var handler = new GetActivityTemplatesQueryHandler(_templates, _logs, _clock);

        ActivityTemplatesResponse result = await handler.HandleAsync(new GetActivityTemplatesQuery(_userId));

        Assert.Equal("Fútbol", Assert.Single(result.Templates).Name);
        Assert.Equal(1200, result.CaloriesToday);
    }
}
