using LightWeight.Training.Application.Commands.TrainingTemplates.UpdateFullTrainingTemplate;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Application.TemplatePlans;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Exceptions;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;
using LightWeight.Training.Domain.ValueObjects;
using NSubstitute;

namespace LightWeight.Training.UnitTests.Application;

public class UpdateFullTrainingTemplateTests
{
    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly Exercise _press = Exercise.Create("Press banca", Laterality.Bilateral,
        new List<MuscleGroups> { MuscleGroups.Chest }, new List<MuscleGroups> { MuscleGroups.Triceps });
    private readonly Exercise _pushdown = Exercise.Create("Extensión en polea", Laterality.Bilateral,
        new List<MuscleGroups> { MuscleGroups.Triceps });
    private readonly Exercise _curl = Exercise.Create("Curl", Laterality.Bilateral,
        new List<MuscleGroups> { MuscleGroups.Biceps });
    private readonly Program _program;
    private readonly TrainingTemplate _template;
    /// <summary>Press x2, pushdown x2</summary>
    private readonly TemplateSession _torso = TemplateSession.Create("Torso");
    /// <summary>Curl x1</summary>
    private readonly TemplateSession _arms = TemplateSession.Create("Brazo");
    private readonly List<Guid> _torsoSets;
    private readonly IProgramRepository _programs = Substitute.For<IProgramRepository>();
    private readonly IExerciseRepository _exercises = Substitute.For<IExerciseRepository>();
    private readonly ITrainingUnitOfWork _uow = Substitute.For<ITrainingUnitOfWork>();

    public UpdateFullTrainingTemplateTests()
    {
        _program = Program.Create(_userId, Periodization.Linear, "Hipertrofia", new List<MuscleGroups>());
        _template = TrainingTemplate.Create("Base", VolumeLandmarks.MEV, TrainingDistribution.FullBody, 7);
        foreach(Exercise exercise in new[] { _press, _press, _pushdown, _pushdown })
        {
            _torso.AddSet(CreateSet(exercise));
        }
        _arms.AddSet(CreateSet(_curl));
        _template.AddSessionTemplate(_torso);
        _template.AddSessionTemplate(_arms);
        _program.AddTrainingTemplate(_template);
        _torsoSets = _torso.TemplateExercises.Select(s => s.Id).ToList();
        _programs.GetByTrainingTemplateIdAsync(_template.Id).Returns(_program);
        _exercises.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>()).Returns(call =>
            new List<Exercise> { _press, _pushdown, _curl }.Where(e => call.Arg<IEnumerable<Guid>>().Contains(e.Id)).ToList());
    }

    private static TemplateSet CreateSet(Exercise exercise)
        => TemplateSet.Create(exercise.Id, RepetitionRange.Create(10, 6), 8, exercise.PrimaryMuscleGroups.ToList(),
            AdvanceTrainingTechniques.Create(true, false, false));

    private Task Update(TemplateChanges changes, Guid? userId = null)
        => new UpdateFullTrainingTemplateCommandHandler(_programs, new TemplateChangesApplier(_exercises), _uow)
            .HandleAsync(new UpdateFullTrainingTemplateCommand(_template.Id, userId ?? _userId, changes));

    private static TemplatePlanExercise Planned(Exercise exercise, int series = 1, string? superSet = null)
        => new(exercise.Id, series, 8, 12, 9, SuperSet: superSet);

    private List<Guid> TorsoExercises() => _torso.TemplateExercises.Select(s => s.ExerciseId).ToList();

    [Fact]
    public async Task ChangesNameAndLandmark_InOneSave()
    {
        // Act
        await Update(new TemplateChanges(Name: "Semana MAV", VolumeLandmark: "mav"));
        // Assert
        Assert.Equal("Semana MAV", _template.Name);
        Assert.Equal(VolumeLandmarks.MAV, _template.VolumeLandmark);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSets_OnlyChangesTheFieldsSent_AndKeepsTheIds()
    {
        // Act
        await Update(new TemplateChanges(UpdateSets: new() { new(_torsoSets.Take(2).ToList(), ExpectedRPE: 9.5m) }));
        // Assert
        Assert.Equal(_torsoSets, _torso.TemplateExercises.Select(s => s.Id));
        TemplateSet set = _torso.TemplateExercises.First();
        Assert.Equal(9.5m, set.ExpectedRPE);
        Assert.Equal((6, 10), (set.RepetitionRange.Min, set.RepetitionRange.Max));
        Assert.Equal(new[] { MuscleGroups.Chest }, set.AimMuscleGroups);
        Assert.True(set.AdvanceTrainingTechniques!.IsDropSet);
        Assert.Equal(8m, _torso.TemplateExercises.Last().ExpectedRPE);
    }

    [Fact]
    public async Task UpdateSets_ChangesRepsMusclesAndRemovesTheTechnique()
    {
        // Act
        await Update(new TemplateChanges(UpdateSets: new()
        {
            new(new() { _torsoSets[0] }, MinReps: 4, MaxReps: 6, AimMuscleGroups: new() { "Chest", "Triceps" }, Technique: "None")
        }));
        // Assert
        TemplateSet set = _torso.TemplateExercises.First();
        Assert.Equal((4, 6), (set.RepetitionRange.Min, set.RepetitionRange.Max));
        Assert.Equal(new[] { MuscleGroups.Chest, MuscleGroups.Triceps }, set.AimMuscleGroups);
        Assert.Equal(AdvanceTrainingTechniques.None, set.AdvanceTrainingTechniques);
    }

    [Fact]
    public async Task UpdateSets_WithMuscleTheExerciseDoesNotWork_ThrowsWithoutSaving()
    {
        // Act
        await Assert.ThrowsAsync<MuscleGroupNotWorkedByExerciseApplicationException>(() =>
            Update(new TemplateChanges(UpdateSets: new() { new(new() { _torsoSets[0] }, AimMuscleGroups: new() { "Quads" }) })));
        // Assert
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddExercises_ByDefault_GoesNextToTheSameExerciseOrAtTheEnd()
    {
        // Act
        await Update(new TemplateChanges(AddExercises: new()
        {
            new(_torso.Id, Planned(_press, 2)),
            new(_torso.Id, Planned(_curl))
        }));
        // Assert
        Assert.Equal(new[] { _press.Id, _press.Id, _press.Id, _press.Id, _pushdown.Id, _pushdown.Id, _curl.Id }, TorsoExercises());
        Assert.Equal(_torsoSets.Take(2), _torso.TemplateExercises.Take(2).Select(s => s.Id));
    }

    [Fact]
    public async Task AddExercises_BeforeASet_IsPlacedThere()
    {
        // Act
        await Update(new TemplateChanges(AddExercises: new() { new(_torso.Id, Planned(_curl, 2), BeforeSetId: _torsoSets[0]) }));
        // Assert
        Assert.Equal(new[] { _curl.Id, _curl.Id, _press.Id, _press.Id, _pushdown.Id, _pushdown.Id }, TorsoExercises());
    }

    [Fact]
    public async Task ReplacingAnExerciseOfASuperSet_KeepsTheSuperSetAndThePosition()
    {
        // Arrange
        Guid superSet = _torso.CreateSuperSet(_torsoSets);
        // Act: the curl takes the place of the press
        await Update(new TemplateChanges
        (
            RemoveSetIds: _torsoSets.Take(2).ToList(),
            AddExercises: new() { new(_torso.Id, Planned(_curl, 2, superSet.ToString()), BeforeSetId: _torsoSets[0]) }
        ));
        // Assert
        Assert.Equal(new[] { _curl.Id, _curl.Id, _pushdown.Id, _pushdown.Id }, TorsoExercises());
        Guid? group = Assert.Single(_torso.TemplateExercises.Select(s => s.SuperSetGroupId).Distinct());
        Assert.NotNull(group);
    }

    [Fact]
    public async Task AddExercises_SharingALabel_FormASuperSet()
    {
        // Act
        await Update(new TemplateChanges(AddExercises: new()
        {
            new(_arms.Id, Planned(_curl, 2, "A")),
            new(_arms.Id, Planned(_pushdown, 2, "A"))
        }));
        // Assert: the curl that was already there stays out
        Assert.Null(_arms.TemplateExercises.First().SuperSetGroupId);
        Assert.Single(_arms.TemplateExercises.Skip(1).Select(s => s.SuperSetGroupId).Distinct());
        Assert.NotNull(_arms.TemplateExercises.Last().SuperSetGroupId);
    }

    [Fact]
    public async Task CreatesAndRemovesSuperSetsOfExistingSets()
    {
        // Act
        await Update(new TemplateChanges(CreateSuperSets: new() { _torsoSets }));
        // Assert
        Guid group = _torso.TemplateExercises.First().SuperSetGroupId!.Value;
        Assert.All(_torso.TemplateExercises, s => Assert.Equal(group, s.SuperSetGroupId));
        // Act
        await Update(new TemplateChanges(RemoveSuperSetIds: new() { group }));
        // Assert
        Assert.All(_torso.TemplateExercises, s => Assert.Null(s.SuperSetGroupId));
    }

    [Fact]
    public async Task RemoveSuperSetIds_Repeated_IsRemovedOnce()
    {
        // Arrange: get_template_detail repeats the id in every set
        Guid group = _torso.CreateSuperSet(_torsoSets);
        // Act
        await Update(new TemplateChanges(RemoveSuperSetIds: new() { group, group }));
        // Assert
        Assert.All(_torso.TemplateExercises, s => Assert.Null(s.SuperSetGroupId));
    }

    [Fact]
    public async Task AddExercises_IgnoresCaseAndSpacesOfTheSuperSetLabels()
    {
        // Act
        await Update(new TemplateChanges(AddExercises: new()
        {
            new(_arms.Id, Planned(_press, 1, "a")),
            new(_arms.Id, Planned(_pushdown, 1, " A "))
        }));
        // Assert
        Guid? group = Assert.Single(_arms.TemplateExercises.Skip(1).Select(s => s.SuperSetGroupId).Distinct());
        Assert.NotNull(group);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // two exercises could form a new superset, which is not what was asked
    public async Task AddExercises_ToASuperSetOfAnotherSession_Throws(bool twoExercises)
    {
        // Arrange
        string group = _torso.CreateSuperSet(_torsoSets).ToString();
        List<TemplateExerciseAddition> additions = new() { new(_arms.Id, Planned(_press, 1, group)) };
        if(twoExercises)
        {
            additions.Add(new(_arms.Id, Planned(_pushdown, 1, group)));
        }
        // Assert
        await Assert.ThrowsAsync<SuperSetNotFoundDomainException>(() => Update(new TemplateChanges(AddExercises: additions)));
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReorderSets_SetsTheNewOrder()
    {
        // Arrange
        List<Guid> newOrder = new() { _torsoSets[2], _torsoSets[3], _torsoSets[0], _torsoSets[1] };
        // Act
        await Update(new TemplateChanges(ReorderSets: new() { new(_torso.Id, newOrder) }));
        // Assert
        Assert.Equal(newOrder, _torso.TemplateExercises.Select(s => s.Id));
    }

    [Fact]
    public async Task ChangesSessions()
    {
        // Act
        await Update(new TemplateChanges
        (
            ReorderSessions: new() { _arms.Id, _torso.Id },
            RenameSessions: new() { new(_arms.Id, "Brazo A") },
            AddSessions: new() { new("Extra", new() { Planned(_curl, 3) }) },
            RemoveSessionIds: new() { _torso.Id }
        ));
        // Assert
        Assert.Equal(new[] { "Brazo A", "Extra" }, _template.TemplateSessions.Select(s => s.Name));
        Assert.Equal(3, _template.TemplateSessions.Last().TemplateExercises.Count);
        Assert.True(_torso.IsDeleted);
    }

    [Fact]
    public async Task LeavingASessionWithoutSets_Throws()
        => await Assert.ThrowsAsync<TemplateChangesLeaveItEmptyApplicationException>(() =>
            Update(new TemplateChanges(RemoveSetIds: _torsoSets)));

    [Fact]
    public async Task RemovingEverySession_Throws()
        => await Assert.ThrowsAsync<TemplateChangesLeaveItEmptyApplicationException>(() =>
            Update(new TemplateChanges(RemoveSessionIds: new() { _torso.Id, _arms.Id })));

    [Fact]
    public async Task RenamingATemplateThatWasAlreadyEmpty_IsAllowed()
    {
        // Arrange
        TrainingTemplate empty = TrainingTemplate.Create("Vacía", VolumeLandmarks.MEV, TrainingDistribution.FullBody, 7);
        // Act
        await new TemplateChangesApplier(_exercises).ApplyAsync(empty, new TemplateChanges(Name: "Nueva"), DateTime.UtcNow);
        // Assert
        Assert.Equal("Nueva", empty.Name);
    }

    [Fact]
    public async Task GrowingOverTheMaximumSets_Throws()
    {
        // Arrange
        List<TemplatePlanSession> sessions = Enumerable.Range(1, 5)
            .Select(i => new TemplatePlanSession($"S{i}", Enumerable.Range(1, 3).Select(_ => Planned(_curl, 20)).ToList()))
            .ToList();
        // Assert: 300 new sets plus the 5 it had
        await Assert.ThrowsAsync<TemplateTooBigApplicationException>(() => Update(new TemplateChanges(AddSessions: sessions)));
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnknownIds_Throw()
    {
        // Arrange
        Guid unknown = Guid.NewGuid();
        // Assert
        await Assert.ThrowsAsync<PlannedSetsNotFoundApplicationException>(() => Update(new(RemoveSetIds: new() { unknown })));
        await Assert.ThrowsAsync<PlannedSetsNotFoundApplicationException>(() => Update(new(UpdateSets: new() { new(new() { unknown }, ExpectedRPE: 8) })));
        await Assert.ThrowsAsync<PlannedSetsNotFoundApplicationException>(() => Update(new(AddExercises: new() { new(_torso.Id, Planned(_curl), unknown) })));
        await Assert.ThrowsAsync<TemplateSessionNotFoundApplicationException>(() => Update(new(AddExercises: new() { new(unknown, Planned(_curl)) })));
        await Assert.ThrowsAsync<PlannedExercisesNotFoundApplicationException>(() =>
            Update(new(AddExercises: new() { new(_torso.Id, new(unknown, 1, 8, 12, 8)) })));
        await Assert.ThrowsAsync<SuperSetNotFoundDomainException>(() => Update(new(RemoveSuperSetIds: new() { unknown })));
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TemplateOfAnotherUser_GivesTheSameErrorAsAMissingOne()
        => await Assert.ThrowsAsync<TrainingTemplateNotFoundApplicationException>(() =>
            Update(new TemplateChanges(Name: "X"), Guid.NewGuid()));

    [Fact]
    public void Validator_RejectsWrongChanges()
    {
        // Arrange
        var validator = new UpdateFullTrainingTemplateCommandValidator();
        bool IsValid(TemplateChanges changes) => validator.Validate(new UpdateFullTrainingTemplateCommand(_template.Id, _userId, changes)).IsValid;
        List<Guid> set = new() { _torsoSets[0] };
        // Assert
        Assert.True(IsValid(new(Name: "X")));
        Assert.True(IsValid(new(UpdateSets: new() { new(set, Technique: "none") })));
        Assert.False(IsValid(new()));
        Assert.False(IsValid(new(Name: " ")));
        Assert.False(IsValid(new(VolumeLandmark: "Mucho")));
        Assert.False(IsValid(new(UpdateSets: new() { new(set) })));
        Assert.False(IsValid(new(UpdateSets: new() { new(set, MinReps: 5) })));
        Assert.False(IsValid(new(UpdateSets: new() { new(set, MinReps: 12, MaxReps: 8) })));
        Assert.False(IsValid(new(UpdateSets: new() { new(set, ExpectedRPE: 11) })));
        Assert.False(IsValid(new(UpdateSets: new() { new(set, Technique: "Gigante") })));
        Assert.False(IsValid(new(UpdateSets: new() { new(set, AimMuscleGroups: new()) })));
        Assert.False(IsValid(new(AddExercises: new() { new(_torso.Id, Planned(_curl, 21)) })));
        Assert.False(IsValid(new(AddSessions: new() { new("Vacía", new()) })));
        Assert.False(IsValid(new(RenameSessions: new() { new(_torso.Id, "") })));
    }
}
