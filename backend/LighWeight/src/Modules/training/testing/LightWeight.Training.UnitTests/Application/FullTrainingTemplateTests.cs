using FluentValidation;
using LightWeight.Training.Application.Commands.TrainingTemplates.CreateFullTrainingTemplate;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Application.Queries.TrainingTemplates.PreviewTrainingTemplate;
using LightWeight.Training.Application.TemplatePlans;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;
using LightWeight.Training.Domain.ValueObjects;
using NSubstitute;

namespace LightWeight.Training.UnitTests.Application;

public class FullTrainingTemplateTests
{
    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly Program _program;
    private readonly Exercise _press = Exercise.Create("Press banca", Laterality.Bilateral,
        new List<MuscleGroups> { MuscleGroups.Chest }, new List<MuscleGroups> { MuscleGroups.Triceps, MuscleGroups.FrontDelts });
    private readonly Exercise _pushdown = Exercise.Create("Extensión en polea", Laterality.Bilateral,
        new List<MuscleGroups> { MuscleGroups.Triceps });
    private readonly Exercise _curl = Exercise.Create("Curl", Laterality.Bilateral,
        new List<MuscleGroups> { MuscleGroups.Biceps });
    private readonly IProgramRepository _programs = Substitute.For<IProgramRepository>();
    private readonly IExerciseRepository _exercises = Substitute.For<IExerciseRepository>();
    private readonly ITrainingUnitOfWork _uow = Substitute.For<ITrainingUnitOfWork>();

    public FullTrainingTemplateTests()
    {
        _program = Program.Create(_userId, Periodization.Linear, "Hipertrofia", new List<MuscleGroups>());
        _programs.GetByIdAsync(_program.Id).Returns(_program);
        _programs.GetAllProgramsOfAUserAsync(_userId).Returns(new List<Program> { _program });
        _programs.GetAllProgramsOfAUserAsync(Arg.Is<Guid>(id => id != _userId)).Returns(new List<Program>());
        _exercises.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>()).Returns(call =>
            new List<Exercise> { _press, _pushdown, _curl }.Where(e => call.Arg<IEnumerable<Guid>>().Contains(e.Id)).ToList());
    }

    private CreateFullTrainingTemplateCommandHandler CreateHandler()
        => new(new TemplatePlanBuilder(_programs, _exercises), _uow);

    private PreviewTrainingTemplateQueryHandler PreviewHandler()
        => new(new TemplatePlanBuilder(_programs, _exercises), _programs, _exercises, new PreviewTrainingTemplateQueryValidator());

    private static TemplatePlan Plan(params TemplatePlanExercise[] exercises)
        => new("Semana MAV", "MAV", "FullBody", 7, new List<TemplatePlanSession> { new("Torso", exercises.ToList()) });

    private TemplatePlanExercise Press(int series = 3, List<string>? muscles = null, string? technique = null, string? superSet = null)
        => new(_press.Id, series, 6, 10, 8.5m, muscles, technique, superSet);

    private TemplatePlanExercise Pushdown(int series = 2, string? superSet = null)
        => new(_pushdown.Id, series, 10, 15, 9, SuperSet: superSet);

    private TemplatePlanExercise Curl(int series = 2)
        => new(_curl.Id, series, 8, 12, 9);

    // ---------------------------------------------------------------- Create

    [Fact]
    public async Task Create_WithValidPlan_StoresTheWholeTemplateInOneSave()
    {
        // Arrange
        TemplatePlan plan = Plan(Press(3, technique: "RestPause"), Pushdown(2));
        plan.Sessions.Add(new TemplatePlanSession("Brazo", new List<TemplatePlanExercise> { Curl(4) }));
        // Act
        Guid id = await CreateHandler().HandleAsync(new CreateFullTrainingTemplateCommand(_program.Id, _userId, plan));
        // Assert
        TrainingTemplate template = Assert.Single(_program.trainingTemplates);
        Assert.Equal(id, template.Id);
        Assert.Equal("Semana MAV", template.Name);
        Assert.Equal(VolumeLandmarks.MAV, template.VolumeLandmark);
        Assert.Equal(1, template.Order);
        Assert.Equal(new[] { "Torso", "Brazo" }, template.TemplateSessions.Select(s => s.Name));
        List<TemplateSet> sets = template.TemplateSessions.First().TemplateExercises.ToList();
        Assert.Equal(new[] { _press.Id, _press.Id, _press.Id, _pushdown.Id, _pushdown.Id }, sets.Select(s => s.ExerciseId));
        Assert.Equal(6, sets[0].RepetitionRange.Min);
        Assert.Equal(10, sets[0].RepetitionRange.Max);
        Assert.Equal(8.5m, sets[0].ExpectedRPE);
        Assert.True(sets[0].AdvanceTrainingTechniques!.IsRestPause);
        Assert.Equal(AdvanceTrainingTechniques.None, sets[3].AdvanceTrainingTechniques);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_WithoutMuscleGroups_UsesThePrimaryOnesOfTheExercise()
    {
        // Act
        await CreateHandler().HandleAsync(new CreateFullTrainingTemplateCommand(_program.Id, _userId, Plan(Press())));
        // Assert
        TemplateSet set = _program.trainingTemplates.Single().TemplateSessions.Single().TemplateExercises.First();
        Assert.Equal(new[] { MuscleGroups.Chest }, set.AimMuscleGroups);
    }

    [Fact]
    public async Task Create_WithSharedLabel_JoinsTheSetsInASuperSet()
    {
        // Act
        await CreateHandler().HandleAsync(new CreateFullTrainingTemplateCommand(
            _program.Id, _userId, Plan(Press(2, superSet: "A"), Pushdown(2, superSet: "A"), Curl())));
        // Assert
        List<TemplateSet> sets = _program.trainingTemplates.Single().TemplateSessions.Single().TemplateExercises.ToList();
        Assert.NotNull(sets[0].SuperSetGroupId);
        Assert.Single(sets.Take(4).Select(s => s.SuperSetGroupId).Distinct());
        Assert.All(sets.Skip(4), s => Assert.Null(s.SuperSetGroupId));
    }

    [Fact]
    public async Task Create_WithUnknownExercises_ListsThemAndSavesNothing()
    {
        // Arrange
        var unknown = Guid.CreateVersion7();
        TemplatePlan plan = Plan(Press(), new TemplatePlanExercise(unknown, 3, 8, 12, 8));
        // Act
        var ex = await Assert.ThrowsAsync<PlannedExercisesNotFoundApplicationException>(
            () => CreateHandler().HandleAsync(new CreateFullTrainingTemplateCommand(_program.Id, _userId, plan)));
        // Assert
        Assert.Contains(unknown.ToString(), ex.Message);
        Assert.DoesNotContain(_press.Id.ToString(), ex.Message);
        Assert.Empty(_program.trainingTemplates);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_WithAMuscleTheExerciseDoesNotWork_ThrowsAndSavesNothing()
    {
        // Act
        // Assert
        await Assert.ThrowsAsync<MuscleGroupNotWorkedByExerciseApplicationException>(
            () => CreateHandler().HandleAsync(new CreateFullTrainingTemplateCommand(
                _program.Id, _userId, Plan(Press(muscles: new List<string> { "Calves" })))));
        Assert.Empty(_program.trainingTemplates);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_ProgramOfAnotherUserOrMissing_GivesTheSameNotFound()
    {
        // Arrange
        Program foreign = Program.Create(Guid.CreateVersion7(), Periodization.Linear, "Ajeno", new List<MuscleGroups>());
        _programs.GetByIdAsync(foreign.Id).Returns(foreign);
        // Act
        // Assert
        await Assert.ThrowsAsync<ProgramNotFoundApplicationException>(
            () => CreateHandler().HandleAsync(new CreateFullTrainingTemplateCommand(foreign.Id, _userId, Plan(Press()))));
        await Assert.ThrowsAsync<ProgramNotFoundApplicationException>(
            () => CreateHandler().HandleAsync(new CreateFullTrainingTemplateCommand(Guid.CreateVersion7(), _userId, Plan(Press()))));
        Assert.Empty(foreign.trainingTemplates);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_UserWithoutPrograms_SaysAProgramIsNeeded()
    {
        // Act
        // Assert
        await Assert.ThrowsAsync<UserWithoutProgramsApplicationException>(
            () => CreateHandler().HandleAsync(new CreateFullTrainingTemplateCommand(_program.Id, Guid.CreateVersion7(), Plan(Press()))));
    }

    // ---------------------------------------------------------------- Validation

    [Fact]
    public void Validator_AcceptsAValidPlan()
    {
        TemplatePlan plan = Plan(Press(technique: "dropset", superSet: "A"), Pushdown(superSet: "A"));
        Assert.True(new TemplatePlanValidator().Validate(plan).IsValid);
    }

    public static TheoryData<TemplatePlan> InvalidPlans()
    {
        Guid id = Guid.CreateVersion7();
        var valid = new TemplatePlanExercise(id, 3, 8, 12, 8);
        var tooManySets = Plan(Enumerable.Repeat(valid with { Series = 20 }, 16).ToArray());
        return new TheoryData<TemplatePlan>
        {
            Plan(valid) with { Name = "" },
            Plan(valid) with { VolumeLandmark = "MAX" },
            Plan(valid) with { TrainingDistribution = "Bro" },
            Plan(valid) with { DurationInDays = 0 },
            Plan(valid) with { Sessions = null! },
            Plan(valid) with { Sessions = new() },
            Plan(valid) with { Sessions = new() { null! } },
            Plan(valid) with { Sessions = Enumerable.Repeat(Plan(valid).Sessions[0], 15).ToList() },
            Plan(),
            Plan(new TemplatePlanExercise[] { null! }),
            Plan(Enumerable.Repeat(valid, 21).ToArray()),
            tooManySets,
            Plan(valid with { ExerciseId = Guid.Empty }),
            Plan(valid with { Series = 0 }),
            Plan(valid with { MinReps = 12, MaxReps = 8 }),
            Plan(valid with { MinReps = 0 }),
            Plan(valid with { MaxReps = 101 }),
            Plan(valid with { ExpectedRPE = 11 }),
            Plan(valid with { Technique = "GiantSet" }),
            Plan(valid with { AimMuscleGroups = new() { "Neck" } }),
            // A superset with a single exercise, even in two entries
            Plan(valid with { SuperSet = "A" }, valid with { SuperSet = "A" })
        };
    }

    [Theory]
    [MemberData(nameof(InvalidPlans))]
    public void Validator_RejectsAnInvalidPlan(TemplatePlan plan)
    {
        Assert.False(new TemplatePlanValidator().Validate(plan).IsValid);
    }

    // ---------------------------------------------------------------- Preview

    [Fact]
    public async Task Preview_SeparatesDirectAndIndirectSetsAndStoresNothing()
    {
        // Arrange
        TemplatePlan plan = Plan(Press(3, new List<string> { "Chest", "Triceps" }), Pushdown(2));
        // Act
        PreviewTrainingTemplateResponse preview = await PreviewHandler()
            .HandleAsync(new PreviewTrainingTemplateQuery(_program.Id, _userId, plan));
        // Assert
        Assert.Equal(5, preview.TotalSets);
        Assert.Null(preview.BaseTemplate);
        PreviewMuscleVolumeResponse triceps = preview.Volume.Single(v => v.MuscleGroup == "Triceps");
        Assert.Equal(2, triceps.DirectSets);
        Assert.Equal(3, triceps.IndirectSets);
        Assert.Null(triceps.DirectSetsDifference);
        PreviewMuscleVolumeResponse chest = preview.Volume.Single(v => v.MuscleGroup == "Chest");
        Assert.Equal(3, chest.DirectSets);
        Assert.Equal(0, chest.IndirectSets);
        Assert.Equal(new[] { "Press banca", "Extensión en polea" }, preview.Sessions.Single().Exercises.Select(e => e.ExerciseName));
        Assert.Empty(_program.trainingTemplates);
    }

    [Fact]
    public async Task Preview_WithBase_ComparesEveryMuscleOfBoth()
    {
        // Arrange: the base has 2 sets of chest and 2 of biceps, and the plan drops the biceps
        Program other = Program.Create(_userId, Periodization.Linear, "Otro programa", new List<MuscleGroups>());
        TrainingTemplate baseTemplate = await new TemplatePlanBuilder(_programs, _exercises).BuildAsync(Plan(Press(2), Curl(2)));
        other.AddTrainingTemplate(baseTemplate);
        _programs.GetByTrainingTemplateIdAsync(baseTemplate.Id).Returns(other);
        // Act
        PreviewTrainingTemplateResponse preview = await PreviewHandler()
            .HandleAsync(new PreviewTrainingTemplateQuery(_program.Id, _userId, Plan(Press(5), Pushdown(1)), baseTemplate.Id));
        // Assert
        Assert.Equal(4, preview.BaseTemplate!.TotalSets);
        Assert.Equal(3, preview.Volume.Single(v => v.MuscleGroup == "Chest").DirectSetsDifference);
        Assert.Equal(-2, preview.Volume.Single(v => v.MuscleGroup == "Biceps").DirectSetsDifference);
        Assert.Equal(1, preview.Volume.Single(v => v.MuscleGroup == "Triceps").DirectSetsDifference);
    }

    [Theory]
    [InlineData(7, 10, 10)]
    [InlineData(14, 10, 5)]
    [InlineData(10, 10, 7)]
    [InlineData(6, 10, 11.7)]
    public async Task Preview_GivesTheDirectSetsPerWeek_WhateverTheTemplateLasts(int durationInDays, int series, double expected)
    {
        // Act
        PreviewTrainingTemplateResponse preview = await PreviewHandler().HandleAsync(
            new PreviewTrainingTemplateQuery(_program.Id, _userId, Plan(Press(series)) with { DurationInDays = durationInDays }));
        // Assert
        Assert.Equal((decimal)expected, preview.Volume.Single(v => v.MuscleGroup == "Chest").DirectSetsPerWeek);
    }

    [Fact]
    public async Task Preview_WithBaseOfAnotherLength_ComparesThemPerWeek()
    {
        // Arrange: 10 sets of chest every 14 days
        TrainingTemplate baseTemplate = await new TemplatePlanBuilder(_programs, _exercises)
            .BuildAsync(Plan(Press(10)) with { DurationInDays = 14 });
        _program.AddTrainingTemplate(baseTemplate);
        _programs.GetByTrainingTemplateIdAsync(baseTemplate.Id).Returns(_program);
        // Act
        PreviewTrainingTemplateResponse preview = await PreviewHandler().HandleAsync(
            new PreviewTrainingTemplateQuery(_program.Id, _userId, Plan(Press(8)), baseTemplate.Id));
        // Assert
        PreviewMuscleVolumeResponse chest = preview.Volume.Single(v => v.MuscleGroup == "Chest");
        Assert.Equal(8, chest.DirectSetsPerWeek);
        Assert.Equal(5, chest.BaseDirectSetsPerWeek);
    }

    [Fact]
    public async Task Preview_PlacesEachMuscleInItsZone_CountingOnlyWeeklyDirectSets()
    {
        // Arrange: chest goes from 5 sets (MEV) to 15 (MAV); triceps has 15 indirect sets but only 5 direct ones
        TrainingTemplate baseTemplate = await new TemplatePlanBuilder(_programs, _exercises).BuildAsync(Plan(Press(5)));
        _program.AddTrainingTemplate(baseTemplate);
        _programs.GetByTrainingTemplateIdAsync(baseTemplate.Id).Returns(_program);
        TemplatePlan plan = Plan(Press(15, new List<string> { "Chest", "Triceps" }), Pushdown(5));
        // Act
        PreviewTrainingTemplateResponse preview = await PreviewHandler()
            .HandleAsync(new PreviewTrainingTemplateQuery(_program.Id, _userId, plan, baseTemplate.Id));
        // Assert
        PreviewMuscleVolumeResponse chest = preview.Volume.Single(v => v.MuscleGroup == "Chest");
        Assert.Equal("MAV", chest.Zone);
        Assert.Equal("MEV", chest.BaseZone);
        Assert.Equal("MEV", preview.Volume.Single(v => v.MuscleGroup == "Triceps").Zone);
    }

    [Fact]
    public async Task Preview_MuscleWithoutLandmarks_HasNoZone()
    {
        // Arrange
        Exercise adduction = Exercise.Create("Aducción en máquina", Laterality.Bilateral, new List<MuscleGroups> { MuscleGroups.Adductors });
        _exercises.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>()).Returns(new List<Exercise> { adduction });
        // Act
        PreviewTrainingTemplateResponse preview = await PreviewHandler().HandleAsync(new PreviewTrainingTemplateQuery(
            _program.Id, _userId, Plan(new TemplatePlanExercise(adduction.Id, 4, 10, 15, 9))));
        // Assert
        Assert.Null(preview.Volume.Single().Zone);
    }

    [Fact]
    public async Task Preview_WithBaseOfAnotherUser_ThrowsNotFound()
    {
        // Arrange
        Program foreign = Program.Create(Guid.CreateVersion7(), Periodization.Linear, "Ajeno", new List<MuscleGroups>());
        TrainingTemplate template = TrainingTemplate.Create("Base", VolumeLandmarks.MEV, TrainingDistribution.FullBody, 7);
        foreign.AddTrainingTemplate(template);
        _programs.GetByTrainingTemplateIdAsync(template.Id).Returns(foreign);
        // Act
        // Assert
        await Assert.ThrowsAsync<TrainingTemplateNotFoundApplicationException>(
            () => PreviewHandler().HandleAsync(new PreviewTrainingTemplateQuery(_program.Id, _userId, Plan(Press()), template.Id)));
    }

    [Fact]
    public async Task Preview_WithInvalidPlan_ThrowsValidationException()
    {
        // Act
        // Assert
        await Assert.ThrowsAsync<ValidationException>(
            () => PreviewHandler().HandleAsync(new PreviewTrainingTemplateQuery(_program.Id, _userId, Plan())));
    }

    [Fact]
    public async Task Create_IgnoresCaseAndSpacesOfTheSuperSetLabels()
    {
        // Arrange
        TemplatePlan plan = Plan(Press(2, superSet: "a"), Pushdown(2, superSet: " A "));
        // Act
        await CreateHandler().HandleAsync(new CreateFullTrainingTemplateCommand(_program.Id, _userId, plan));
        // Assert
        Assert.True(new TemplatePlanValidator().Validate(plan).IsValid);
        Guid? group = Assert.Single(_program.trainingTemplates.Single().TemplateSessions.Single().TemplateExercises
            .Select(s => s.SuperSetGroupId).Distinct());
        Assert.NotNull(group);
    }

    [Fact]
    public async Task Preview_WithABaseOfAnotherLength_GivesTheDifferencePerWeek()
    {
        // Arrange: the same 7 sets, in 7 days and in 14
        Guid baseId = await CreateHandler().HandleAsync(new CreateFullTrainingTemplateCommand(_program.Id, _userId, Plan(Press(7))));
        _programs.GetByTrainingTemplateIdAsync(baseId).Returns(_program);
        // Act
        PreviewTrainingTemplateResponse preview = await PreviewHandler().HandleAsync(
            new PreviewTrainingTemplateQuery(_program.Id, _userId, Plan(Press(7)) with { DurationInDays = 14 }, baseId));
        // Assert
        PreviewMuscleVolumeResponse chest = preview.Volume.Single(v => v.MuscleGroup == "Chest");
        Assert.Equal(0, chest.DirectSetsDifference);
        Assert.Equal(-3.5m, chest.DirectSetsPerWeekDifference);
    }
}
