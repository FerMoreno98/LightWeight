using LightWeight.Training.Application.Commands.TrainingTemplates.CreateTrainingTemplate;
using LightWeight.Training.Application.Commands.TrainingTemplates.DeleteTrainingTemplate;
using LightWeight.Training.Application.Commands.TrainingTemplates.DuplicateTrainingTemplate;
using LightWeight.Training.Application.Commands.TrainingTemplates.RenameTrainingTemplate;
using LightWeight.Training.Application.Commands.TrainingTemplates.ChangeTrainingTemplateVolumeLandmark;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Application.Queries.TrainingTemplates.GetUserTrainingTemplates;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;
using LightWeight.Training.Domain.ValueObjects;
using NSubstitute;

namespace LightWeight.Training.UnitTests.Application;

public class TrainingTemplateTests
{
    private static Program CreateProgram(Guid userId)
    {
        return Program.Create
        (
            userId,
            Periodization.Linear,
            "ValidProgramName",
            new List<MuscleGroups>()
        );
    }

    private static Macrocycle CreateMacrocycleInWeekOf(Guid userId, Guid programId, Guid trainingTemplateId)
    {
        Macrocycle macrocycle = Macrocycle.Create(userId, TrainingStage.Bulk, null, DateTime.UtcNow, null);
        Mesocycle mesocycle = macrocycle.PlanMesocycle(programId, 8, null, null, DateTime.UtcNow);
        macrocycle.PlanMicrocycle(mesocycle.Id, trainingTemplateId, DateTime.UtcNow);
        return macrocycle;
    }

    [Theory]
    [InlineData("Hipertrofia base","MV","FullBody",7)]
    [InlineData("Deload","MAV","UpperLower",5)]
    [InlineData("Bloque 3","MRV","PushPullLegs",10)]
    public async Task CreateTrainingTemplateCommand_WithValidData_AddsTheTemplateToTheProgram
    (
        string Name,
        string VolumeLandmark,
        string TrainingDistribution,
        int DurationInDays
    )
    {
        // Arrange
        Guid UserId = Guid.CreateVersion7();
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(UserId);
        _programRepository.GetByIdAsync(program.Id).Returns(program);
        CreateTrainingTemplateCommandHandler commandHandler = new CreateTrainingTemplateCommandHandler
        (
            _programRepository,
            _Uow
        );
        CreateTrainingTemplateCommand command = new CreateTrainingTemplateCommand
        (
            program.Id,
            UserId,
            Name,
            VolumeLandmark,
            TrainingDistribution,
            DurationInDays
        );
        // Act
        Guid TemplateId = await commandHandler.HandleAsync(command,default);
        // Assert
        Assert.NotEqual(Guid.Empty,TemplateId);
        TrainingTemplate template = Assert.Single(program.trainingTemplates);
        Assert.Equal(TemplateId, template.Id);
        Assert.Equal(Name, template.Name);
        Assert.Equal(DurationInDays, template.DurationInDays);
        Assert.Equal(1, template.Order);
        await _Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateTrainingTemplateCommand_ProgramNotFound_ThrowApplicationException()
    {
        // Arrange
        var fakeProgramId = Guid.CreateVersion7();
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        _programRepository.GetByIdAsync(fakeProgramId).Returns((Program?) null);
        CreateTrainingTemplateCommandHandler commandHandler =
            new CreateTrainingTemplateCommandHandler(_programRepository,_Uow);
        // Act
        // Assert
        await Assert.ThrowsAsync<ProgramNotFoundApplicationException>
        (
            () => commandHandler.HandleAsync(new CreateTrainingTemplateCommand(fakeProgramId,Guid.CreateVersion7(),"ValidTemplateName","MV","FullBody",7),default)
        );
        await _Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateTrainingTemplateCommand_UserIdDoesNotCorrespondWithProgramUserId_ThrowApplicationException()
    {
        // Arrange
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(Guid.CreateVersion7());
        _programRepository.GetByIdAsync(program.Id).Returns(program);
        CreateTrainingTemplateCommandHandler commandHandler =
            new CreateTrainingTemplateCommandHandler(_programRepository,_Uow);
        // Act
        // Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>
        (
            () => commandHandler.HandleAsync(new CreateTrainingTemplateCommand(program.Id,Guid.CreateVersion7(),"ValidTemplateName","MV","FullBody",7),default)
        );
        Assert.Empty(program.trainingTemplates);
        await _Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteTrainingTemplateCommand_WhenHappyPath_SoftDeletesTheTemplateAndSaves()
    {
        // Arrange
        var userId = Guid.CreateVersion7();
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(userId);
        TrainingTemplate template = TrainingTemplate.Create("ValidTemplateName",VolumeLandmarks.MEV,TrainingDistribution.FullBody,7);
        TemplateSession session = TemplateSession.Create("ValidName");
        template.AddSessionTemplate(session);
        program.AddTrainingTemplate(template);
        _programRepository.GetByTrainingTemplateIdAsync(template.Id).Returns(program);
        DeleteTrainingTemplateCommandHandler commandHandler =
            new DeleteTrainingTemplateCommandHandler(_Uow,_programRepository,Substitute.For<IMacrocycleRepository>());
        // Act
        await commandHandler.HandleAsync(new DeleteTrainingTemplateCommand(template.Id,userId),default);
        // Assert
        Assert.True(template.IsDeleted);
        Assert.True(session.IsDeleted);
        Assert.Empty(program.trainingTemplates);
        await _Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteTrainingTemplateCommand_UserIdDoesNotCorrespondWithProgramUserId_ThrowApplicationException()
    {
        // Arrange
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(Guid.CreateVersion7());
        TrainingTemplate template = TrainingTemplate.Create("ValidTemplateName",VolumeLandmarks.MEV,TrainingDistribution.FullBody,7);
        program.AddTrainingTemplate(template);
        _programRepository.GetByTrainingTemplateIdAsync(template.Id).Returns(program);
        DeleteTrainingTemplateCommandHandler commandHandler =
            new DeleteTrainingTemplateCommandHandler(_Uow,_programRepository,Substitute.For<IMacrocycleRepository>());
        // Act
        // Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>
        (
            () => commandHandler.HandleAsync(new DeleteTrainingTemplateCommand(template.Id,Guid.CreateVersion7()),default)
        );
        Assert.False(template.IsDeleted);
        await _Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, false, false)] // the current week needs an explicit confirmation
    [InlineData(true, true, true)]
    [InlineData(false, false, true)] // any other template does not
    public async Task DeleteTrainingTemplateCommand_OnlyDeletesTheCurrentWeekTemplateWhenAllowed(bool isCurrentWeek, bool allowCurrentWeek, bool isDeleted)
    {
        // Arrange
        var userId = Guid.CreateVersion7();
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        IMacrocycleRepository _macrocycleRepository = Substitute.For<IMacrocycleRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(userId);
        TrainingTemplate template = TrainingTemplate.Create("Base",VolumeLandmarks.MEV,TrainingDistribution.FullBody,7);
        TrainingTemplate other = TrainingTemplate.Create("Otra",VolumeLandmarks.MAV,TrainingDistribution.FullBody,7);
        program.AddTrainingTemplate(template);
        program.AddTrainingTemplate(other);
        _programRepository.GetByTrainingTemplateIdAsync(template.Id).Returns(program);
        Macrocycle macrocycle = CreateMacrocycleInWeekOf(userId, program.Id, isCurrentWeek ? template.Id : other.Id);
        _macrocycleRepository.GetActiveOfAUserAsync(userId).Returns(macrocycle);
        DeleteTrainingTemplateCommandHandler commandHandler =
            new DeleteTrainingTemplateCommandHandler(_Uow,_programRepository,_macrocycleRepository);
        // Act
        Exception? exception = await Record.ExceptionAsync(
            () => commandHandler.HandleAsync(new DeleteTrainingTemplateCommand(template.Id,userId,allowCurrentWeek),default));
        // Assert
        Assert.Equal(isDeleted, template.IsDeleted);
        if(isDeleted)
        {
            Assert.Null(exception);
        }
        else
        {
            Assert.IsType<TemplateOfCurrentWeekApplicationException>(exception);
        }
        await _Uow.Received(isDeleted ? 1 : 0).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DuplicateTrainingTemplateCommand_WhenHappyPath_AddsTheCopyToTheProgramAndSaves()
    {
        // Arrange
        var userId = Guid.CreateVersion7();
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(userId);
        TrainingTemplate template = TrainingTemplate.Create("ValidTemplateName",VolumeLandmarks.MEV,TrainingDistribution.FullBody,7);
        template.AddSessionTemplate(TemplateSession.Create("ValidName"));
        program.AddTrainingTemplate(template);
        _programRepository.GetByTrainingTemplateIdAsync(template.Id).Returns(program);
        DuplicateTrainingTemplateCommandHandler commandHandler =
            new DuplicateTrainingTemplateCommandHandler(_programRepository,_Uow);
        // Act
        Guid copyId = await commandHandler.HandleAsync(new DuplicateTrainingTemplateCommand(template.Id,userId),default);
        // Assert
        Assert.NotEqual(template.Id, copyId);
        TrainingTemplate copy = Assert.Single(program.trainingTemplates, t => t.Id == copyId);
        Assert.Single(copy.TemplateSessions);
        await _Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DuplicateTrainingTemplateCommand_TemplateNotFound_ThrowApplicationException()
    {
        // Arrange
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        _programRepository.GetByTrainingTemplateIdAsync(Arg.Any<Guid>()).Returns((Program?)null);
        DuplicateTrainingTemplateCommandHandler commandHandler =
            new DuplicateTrainingTemplateCommandHandler(_programRepository,_Uow);
        // Act
        // Assert
        await Assert.ThrowsAsync<TrainingTemplateNotFoundApplicationException>
        (
            () => commandHandler.HandleAsync(new DuplicateTrainingTemplateCommand(Guid.CreateVersion7(),Guid.CreateVersion7()),default)
        );
        await _Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DuplicateTrainingTemplateCommand_UserIdDoesNotCorrespondWithProgramUserId_ThrowApplicationException()
    {
        // Arrange
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(Guid.CreateVersion7());
        TrainingTemplate template = TrainingTemplate.Create("ValidTemplateName",VolumeLandmarks.MEV,TrainingDistribution.FullBody,7);
        program.AddTrainingTemplate(template);
        _programRepository.GetByTrainingTemplateIdAsync(template.Id).Returns(program);
        DuplicateTrainingTemplateCommandHandler commandHandler =
            new DuplicateTrainingTemplateCommandHandler(_programRepository,_Uow);
        // Act
        // Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>
        (
            () => commandHandler.HandleAsync(new DuplicateTrainingTemplateCommand(template.Id,Guid.CreateVersion7()),default)
        );
        Assert.Single(program.trainingTemplates);
        await _Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetUserTrainingTemplate_ReturnsDataSuccessfullyAsync()
    {
        var userId = Guid.CreateVersion7();
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        Program program = CreateProgram(userId);
        TrainingTemplate trainingTemplate = TrainingTemplate.Create
        (
            "ValidTemplateName",
            VolumeLandmarks.MAV,
            TrainingDistribution.FullBody,
            7
        );
        TemplateSession templateSession = TemplateSession.Create
        (
            "ValidName"
        );
        List<MuscleGroups> muscleGroups = new List<MuscleGroups>
        {
            MuscleGroups.Back,
            MuscleGroups.Biceps,
            MuscleGroups.Biceps,
            MuscleGroups.Chest
        };

        Exercise exercise = Exercise.Create
        (
            "exercis1",
            Laterality.Bilateral,
            muscleGroups
        );
        Exercise exercise2 = Exercise.Create
        (
            "exercis2",
            Laterality.Bilateral,
            new List<MuscleGroups>()
        );
        Exercise exercise3 = Exercise.Create
        (
            "exercis3",
            Laterality.Bilateral,
            muscleGroups
        );
        AdvanceTrainingTechniques advanceTrainingTechniques = AdvanceTrainingTechniques.Create(false,false,false);
        RepetitionRange repetitionRange = RepetitionRange.Create(6,8);
        TemplateSet set1 = TemplateSet.Create
        (
            exercise.Id,
            repetitionRange,
            8,
            muscleGroups,
            advanceTrainingTechniques
        );
        TemplateSet set2 = TemplateSet.Create
        (
            exercise2.Id,
            repetitionRange,
            8,
            muscleGroups,
            advanceTrainingTechniques
        );
        TemplateSet set3 = TemplateSet.Create
        (
            exercise3.Id,
            repetitionRange,
            8,
            muscleGroups,
            advanceTrainingTechniques
        );
        templateSession.AddSet(set1);
        templateSession.AddSet(set2);
        templateSession.AddSet(set3);
        trainingTemplate.AddSessionTemplate(templateSession);
        program.AddTrainingTemplate(trainingTemplate);
        _programRepository
            .GetAllProgramsOfAUserAsync(userId)
                .Returns(new List<Program> { program });
        GetUserTrainingTemplatesQuery query = new GetUserTrainingTemplatesQuery
        (
            userId
        );
        GetUserTrainingTemplatesQueryHandler queryHandler =
        new GetUserTrainingTemplatesQueryHandler(_programRepository);
        // act
        var result = await queryHandler.HandleAsync(query,default);
        // assert
        var response = Assert.Single(result);
        Assert.Equal(trainingTemplate.Id, response.Id);
        Assert.Equal(program.Id, response.ProgramId);
        Assert.Equal(program.Name, response.ProgramName);
        Assert.Equal(6, response.TotalVolume["Biceps"]);
        Assert.Equal(3, response.TotalVolume["Back"]);
        Assert.Equal(3, response.TotalVolume["Chest"]);
    }

    [Fact]
    public async Task RenameTrainingTemplateCommand_WhenHappyPath_RenamesTheTemplateAndSaves()
    {
        // Arrange
        var userId = Guid.CreateVersion7();
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(userId);
        TrainingTemplate template = TrainingTemplate.Create("Old name",VolumeLandmarks.MEV,TrainingDistribution.FullBody,7);
        program.AddTrainingTemplate(template);
        _programRepository.GetByTrainingTemplateIdAsync(template.Id).Returns(program);
        RenameTrainingTemplateCommandHandler commandHandler =
            new RenameTrainingTemplateCommandHandler(_programRepository,_Uow);
        // Act
        await commandHandler.HandleAsync(new RenameTrainingTemplateCommand(template.Id,userId,"New name"),default);
        // Assert
        Assert.Equal("New name", template.Name);
        await _Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RenameTrainingTemplateCommand_TemplateNotFound_ThrowApplicationException()
    {
        // Arrange
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        _programRepository.GetByTrainingTemplateIdAsync(Arg.Any<Guid>()).Returns((Program?)null);
        RenameTrainingTemplateCommandHandler commandHandler =
            new RenameTrainingTemplateCommandHandler(_programRepository,_Uow);
        // Act
        // Assert
        await Assert.ThrowsAsync<TrainingTemplateNotFoundApplicationException>
        (
            () => commandHandler.HandleAsync(new RenameTrainingTemplateCommand(Guid.CreateVersion7(),Guid.CreateVersion7(),"New name"),default)
        );
        await _Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RenameTrainingTemplateCommand_UserIdDoesNotCorrespondWithProgramUserId_ThrowApplicationException()
    {
        // Arrange
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(Guid.CreateVersion7());
        TrainingTemplate template = TrainingTemplate.Create("Old name",VolumeLandmarks.MEV,TrainingDistribution.FullBody,7);
        program.AddTrainingTemplate(template);
        _programRepository.GetByTrainingTemplateIdAsync(template.Id).Returns(program);
        RenameTrainingTemplateCommandHandler commandHandler =
            new RenameTrainingTemplateCommandHandler(_programRepository,_Uow);
        // Act
        // Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>
        (
            () => commandHandler.HandleAsync(new RenameTrainingTemplateCommand(template.Id,Guid.CreateVersion7(),"New name"),default)
        );
        Assert.Equal("Old name", template.Name);
        await _Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("Deload", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void RenameTrainingTemplateCommandValidator_ValidatesTheName(string name, bool isValid)
    {
        // Arrange
        var validator = new RenameTrainingTemplateCommandValidator();
        // Act
        var result = validator.Validate(new RenameTrainingTemplateCommand(Guid.CreateVersion7(),Guid.CreateVersion7(),name));
        // Assert
        Assert.Equal(isValid, result.IsValid);
    }

    [Fact]
    public void RenameTrainingTemplateCommandValidator_WithTooLongName_IsNotValid()
    {
        // Arrange
        var validator = new RenameTrainingTemplateCommandValidator();
        string name = new string('a', TrainingTemplate.NameMaxLength + 1);
        // Act
        var result = validator.Validate(new RenameTrainingTemplateCommand(Guid.CreateVersion7(),Guid.CreateVersion7(),name));
        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public void CreateTrainingTemplateCommandValidator_WithEmptyName_IsNotValid()
    {
        // Arrange
        var validator = new CreateTrainingTemplateCommandValidator();
        // Act
        var result = validator.Validate(new CreateTrainingTemplateCommand(Guid.CreateVersion7(),Guid.CreateVersion7(),"","MEV","FullBody",7));
        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task DuplicateTrainingTemplateCommand_WithNameAndLandmark_CreatesTheCopyAtThatLevel()
    {
        // Arrange
        var userId = Guid.CreateVersion7();
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(userId);
        TrainingTemplate template = TrainingTemplate.Create("Base",VolumeLandmarks.MEV,TrainingDistribution.FullBody,7);
        program.AddTrainingTemplate(template);
        _programRepository.GetByTrainingTemplateIdAsync(template.Id).Returns(program);
        DuplicateTrainingTemplateCommandHandler commandHandler =
            new DuplicateTrainingTemplateCommandHandler(_programRepository,_Uow);
        // Act
        Guid copyId = await commandHandler.HandleAsync(new DuplicateTrainingTemplateCommand(template.Id,userId,"Pico","mrv"),default);
        // Assert
        TrainingTemplate copy = Assert.Single(program.trainingTemplates, t => t.Id == copyId);
        Assert.Equal("Pico", copy.Name);
        Assert.Equal(VolumeLandmarks.MRV, copy.VolumeLandmark);
        await _Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("Acumulación", "MAV", true)]
    [InlineData(null, "mev", true)]
    [InlineData("", null, false)]
    [InlineData(null, "Max", false)]
    public void DuplicateTrainingTemplateCommandValidator_ValidatesTheOptionalFields(string? name, string? volumeLandmark, bool isValid)
    {
        // Arrange
        var validator = new DuplicateTrainingTemplateCommandValidator();
        // Act
        var result = validator.Validate(new DuplicateTrainingTemplateCommand(Guid.CreateVersion7(),Guid.CreateVersion7(),name,volumeLandmark));
        // Assert
        Assert.Equal(isValid, result.IsValid);
    }

    [Fact]
    public async Task ChangeTrainingTemplateVolumeLandmarkCommand_WhenHappyPath_ChangesTheLandmarkAndSaves()
    {
        // Arrange
        var userId = Guid.CreateVersion7();
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(userId);
        TrainingTemplate template = TrainingTemplate.Create("Base",VolumeLandmarks.MEV,TrainingDistribution.FullBody,7);
        program.AddTrainingTemplate(template);
        _programRepository.GetByTrainingTemplateIdAsync(template.Id).Returns(program);
        var commandHandler = new ChangeTrainingTemplateVolumeLandmarkCommandHandler(_programRepository,_Uow);
        // Act
        await commandHandler.HandleAsync(new ChangeTrainingTemplateVolumeLandmarkCommand(template.Id,userId,"mav"),default);
        // Assert
        Assert.Equal(VolumeLandmarks.MAV, template.VolumeLandmark);
        await _Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChangeTrainingTemplateVolumeLandmarkCommand_TemplateNotFound_ThrowApplicationException()
    {
        // Arrange
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        _programRepository.GetByTrainingTemplateIdAsync(Arg.Any<Guid>()).Returns((Program?)null);
        var commandHandler = new ChangeTrainingTemplateVolumeLandmarkCommandHandler(_programRepository,_Uow);
        // Act
        // Assert
        await Assert.ThrowsAsync<TrainingTemplateNotFoundApplicationException>
        (
            () => commandHandler.HandleAsync(new ChangeTrainingTemplateVolumeLandmarkCommand(Guid.CreateVersion7(),Guid.CreateVersion7(),"MAV"),default)
        );
        await _Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChangeTrainingTemplateVolumeLandmarkCommand_UserIdDoesNotCorrespondWithProgramUserId_ThrowApplicationException()
    {
        // Arrange
        IProgramRepository _programRepository = Substitute.For<IProgramRepository>();
        ITrainingUnitOfWork _Uow = Substitute.For<ITrainingUnitOfWork>();
        Program program = CreateProgram(Guid.CreateVersion7());
        TrainingTemplate template = TrainingTemplate.Create("Base",VolumeLandmarks.MEV,TrainingDistribution.FullBody,7);
        program.AddTrainingTemplate(template);
        _programRepository.GetByTrainingTemplateIdAsync(template.Id).Returns(program);
        var commandHandler = new ChangeTrainingTemplateVolumeLandmarkCommandHandler(_programRepository,_Uow);
        // Act
        // Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>
        (
            () => commandHandler.HandleAsync(new ChangeTrainingTemplateVolumeLandmarkCommand(template.Id,Guid.CreateVersion7(),"MAV"),default)
        );
        Assert.Equal(VolumeLandmarks.MEV, template.VolumeLandmark);
        await _Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("MRV", true)]
    [InlineData("mv", true)]
    [InlineData("", false)]
    [InlineData("Max", false)]
    public void ChangeTrainingTemplateVolumeLandmarkCommandValidator_ValidatesTheLandmark(string volumeLandmark, bool isValid)
    {
        // Arrange
        var validator = new ChangeTrainingTemplateVolumeLandmarkCommandValidator();
        // Act
        var result = validator.Validate(new ChangeTrainingTemplateVolumeLandmarkCommand(Guid.CreateVersion7(),Guid.CreateVersion7(),volumeLandmark));
        // Assert
        Assert.Equal(isValid, result.IsValid);
    }
}
