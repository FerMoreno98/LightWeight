using LightWeight.Dashboard.Application.Projections.Training;
using LightWeight.Dashboard.Application.Projectors.Training;
using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.Dashboard.Application.Queries.Training.GetExercisesProgress;
using LightWeight.Dashboard.Application.Queries.Training.GetSessionsPerformance;
using LightWeight.Dashboard.Application.Queries.Training.GetTrainingLocations;
using LightWeight.Dashboard.Application.Queries.Training.GetTrainingVolume;
using LightWeight.Dashboard.UnitTests.Fakes;
using LightWeight.shared.Contracts.Training;

namespace LightWeight.Dashboard.UnitTests.Application;

public class TrainingProjectionsTests
{
    private static readonly DateTime Monday = TrainingData.Monday;

    // ---------------------------------------------------------------- Projector

    private static TrainingSessionFinishedIntegrationEvent Finished(Guid sessionId, Guid userId, params PerformedSetSnapshot[] sets)
        => new(sessionId, userId, Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), 2, "Torso A",
            Monday, Monday.AddHours(1), 7, 4, 8, sets, Monday.AddHours(1));

    private static PerformedSetSnapshot Set(Guid setId, int order, int reps, bool planned = true)
        => new(setId, order, Guid.CreateVersion7(), "Press banca", reps, 100m, 8m, false, planned ? "DropSet" : null, planned,
            ["Chest", "Triceps"], planned ? ["Chest"] : null, planned ? 8 : null, planned ? 10 : null);

    [Fact]
    public async Task SessionFinished_StoresTheSessionAndEverySet()
    {
        // Arrange
        var store = new InMemoryTrainingProjectionStore();
        Guid sessionId = Guid.CreateVersion7(), userId = Guid.CreateVersion7(), planned = Guid.CreateVersion7(), extra = Guid.CreateVersion7();
        // Act
        await new TrainingSessionProjector(store).HandleAsync(Finished(sessionId, userId, Set(planned, 1, 10), Set(extra, 2, 8, planned: false)));
        // Assert
        var session = Assert.Single(store.Sessions.Values);
        Assert.Equal((sessionId, userId, 2, "Torso A"), (session.SessionId, session.UserId, session.WeekNumber, session.Name));
        Assert.Equal((7, 4, 8), (session.Motivation, session.Sleep, session.Doms));

        var plannedSet = store.Sets[planned];
        Assert.Equal((sessionId, userId, 1, 10, "DropSet", true), (plannedSet.SessionId, plannedSet.UserId, plannedSet.Order, plannedSet.Repetitions, plannedSet.Technique, plannedSet.IsPlanned));
        Assert.Equal(["Chest"], plannedSet.PlannedMuscleGroups!);
        Assert.Equal(["Chest", "Triceps"], plannedSet.ExerciseMuscleGroups);
        Assert.Equal((8, 10), (plannedSet.PlannedMinReps, plannedSet.PlannedMaxReps));

        var extraSet = store.Sets[extra];
        Assert.Null(extraSet.PlannedMuscleGroups);
        Assert.Null(extraSet.PlannedMinReps);
    }

    [Fact]
    public async Task SessionFinishedTwice_LeavesTheSameSessionAndSets()
    {
        // Arrange: the second time comes from a rebuild
        var store = new InMemoryTrainingProjectionStore();
        var projector = new TrainingSessionProjector(store);
        Guid sessionId = Guid.CreateVersion7(), userId = Guid.CreateVersion7(), set1 = Guid.CreateVersion7(), set2 = Guid.CreateVersion7();
        var @event = Finished(sessionId, userId, Set(set1, 1, 10), Set(set2, 2, 8));
        // Act
        await projector.HandleAsync(@event);
        await projector.HandleAsync(@event);
        // Assert
        Assert.Single(store.Sessions);
        Assert.Equal(2, store.Sets.Count);
    }

    // ---------------------------------------------------------------- Queries

    [Fact]
    public async Task Volume_ReturnsTheWeeksOfTheUser()
    {
        // Arrange
        var data = new TrainingData();
        data.Set(data.Session(Monday), data.Bench, 100, 10, 8);
        var other = new TrainingData();
        other.Set(other.Session(Monday), other.Bench, 100, 10, 8);
        var store = data.Store();
        foreach (var s in other.Sessions) store.Sessions[s.SessionId] = s;
        foreach (var s in other.Sets) store.Sets[s.SetId] = s;
        // Act
        var weeks = await new GetTrainingVolumeQueryHandler(store).HandleAsync(new GetTrainingVolumeQuery(data.UserId));
        // Assert
        var week = Assert.Single(weeks);
        Assert.Equal(1, week.SetsByMuscle["Chest"]);
    }

    [Fact]
    public async Task SessionsPerformance_ReturnsEverySessionWithItsWellbeing()
    {
        // Arrange
        var data = new TrainingData();
        data.Set(data.Session(Monday, sleep: 8), data.Bench, 100, 10, 8);
        data.Set(data.Session(Monday.AddDays(7), sleep: 4, doms: 8, motivation: 5), data.Bench, 100, 8, 8);  // 133.3 → −4.8 %
        // Act
        var sessions = await new GetSessionsPerformanceQueryHandler(data.Store(), new InMemoryNutritionProjectionStore(), new InMemoryBodyMetricsProjectionStore()).HandleAsync(new GetSessionsPerformanceQuery(data.UserId));
        // Assert
        Assert.Equal(2, sessions.Count);
        Assert.Null(sessions[0].Performance);
        Assert.Equal((-4.8m, 1, 5, 4, 8), (sessions[1].Performance, sessions[1].ComparedExercises, sessions[1].Motivation, sessions[1].Sleep, sessions[1].Doms));
    }

    [Fact]
    public async Task SessionsPerformance_OfAMacrocycle_OnlyItsSessions_ComparedWithinIt()
    {
        // Arrange: the first bench of the current macrocycle comes after one of the previous macrocycle
        var data = new TrainingData();
        Guid previous = Guid.CreateVersion7(), current = Guid.CreateVersion7();
        data.Set(data.Session(Monday, macrocycleId: previous), data.Bench, 100, 10, 8);                // 140
        data.Set(data.Session(Monday.AddDays(7), macrocycleId: current), data.Bench, 100, 10, 7);      // 143.3
        data.Set(data.Session(Monday.AddDays(14), macrocycleId: current), data.Bench, 100, 8, 8);      // 133.3
        // Act
        var all = await new GetSessionsPerformanceQueryHandler(data.Store(), new InMemoryNutritionProjectionStore(), new InMemoryBodyMetricsProjectionStore()).HandleAsync(new GetSessionsPerformanceQuery(data.UserId));
        var inMacrocycle = await new GetSessionsPerformanceQueryHandler(data.Store(), new InMemoryNutritionProjectionStore(), new InMemoryBodyMetricsProjectionStore()).HandleAsync(new GetSessionsPerformanceQuery(data.UserId, current));
        // Assert: in the history the first session of the macrocycle is compared with the previous one; within it, it has nothing to compare with
        Assert.Equal([null, 2.4m, -7m], all.Select(s => s.Performance));
        Assert.Equal([null, -7m], inMacrocycle.Select(s => s.Performance));
    }

    [Fact]
    public async Task ExercisesProgress_FromTheMostRecentlyTrained_WithTheirTrend()
    {
        // Arrange
        var data = new TrainingData();
        data.Set(data.Session(Monday), data.Bench, 100, 10, 8);                  // 140
        data.Set(data.Session(Monday.AddDays(2)), data.Squat, 0, 10, 8, bodyWeight: true);
        data.Set(data.Session(Monday.AddDays(7)), data.Bench, 100, 10, 7);       // 143.3
        // Act
        var exercises = await new GetExercisesProgressQueryHandler(data.Store()).HandleAsync(new GetExercisesProgressQuery(data.UserId));
        // Assert
        Assert.Equal([data.Bench, data.Squat], exercises.Select(e => e.ExerciseId));
        Assert.Equal((2, 143.3m, 2.4m), (exercises[0].Sessions, exercises[0].LastEstimatedOneRepMax, exercises[0].Trend));
        Assert.Equal((1, (decimal?)null, (decimal?)null), (exercises[1].Sessions, exercises[1].LastEstimatedOneRepMax, exercises[1].Trend));
    }

    [Fact]
    public async Task ExerciseProgress_ReturnsProgressionFatigueAndTheRecentSessions()
    {
        // Arrange
        var data = new TrainingData();
        var first = data.Session(Monday, sleep: 8);
        data.Set(first, data.Bench, 100, 10, 8);
        data.Set(first, data.Bench, 100, 8, 9);
        data.Set(data.Session(Monday.AddDays(7), sleep: 4), data.Bench, 105, 10, 8);
        // Act
        var progress = await new GetExerciseProgressQueryHandler(data.Store()).HandleAsync(new GetExerciseProgressQuery(data.UserId, data.Bench));
        // Assert
        Assert.NotNull(progress);
        Assert.Equal("Press banca", progress.Name);
        Assert.Equal([140m, 147m], progress.Progression.Select(p => p.EstimatedOneRepMax));
        Assert.Equal([100m, 105m], progress.Progression.Select(p => p.BestWeight));
        Assert.Equal([8, 4], progress.Progression.Select(p => p.Sleep));
        var fatigue = Assert.Single(progress.Fatigue);
        Assert.Equal(("Hypertrophy", 7.1m), (fatigue.Zone, fatigue.FirstToSecond));
        // The table goes from the most recent session
        Assert.Equal([Monday.AddDays(7), Monday], progress.RecentSessions.Select(s => s.PerformedAt));
        Assert.Equal([1, 2], progress.RecentSessions[1].Sets.Select(s => s.Order));
    }

    [Fact]
    public async Task ExercisesProgress_FilteredByMacrocycle_OnlyTheExercisesPerformedInIt()
    {
        // Arrange: squat only in the previous macrocycle
        var data = new TrainingData();
        Guid previous = Guid.CreateVersion7(), current = Guid.CreateVersion7();
        data.Set(data.Session(Monday, macrocycleId: previous), data.Squat, 100, 10, 8);
        data.Set(data.Session(Monday.AddDays(1), macrocycleId: previous), data.Bench, 100, 10, 8);   // 140
        data.Set(data.Session(Monday.AddDays(7), macrocycleId: current), data.Bench, 100, 10, 7);    // 143.3
        // Act
        var exercises = await new GetExercisesProgressQueryHandler(data.Store())
            .HandleAsync(new GetExercisesProgressQuery(data.UserId, ExercisesMacrocycleId: current));
        // Assert: the marks are still the historical ones
        var bench = Assert.Single(exercises);
        Assert.Equal((data.Bench, 2, 143.3m, 2.4m), (bench.ExerciseId, bench.Sessions, bench.LastEstimatedOneRepMax, bench.Trend));
    }

    [Fact]
    public async Task ExercisesProgress_MarksOfTheMacrocycle_IgnoreTheSessionsOfOtherMacrocycles()
    {
        // Arrange
        var data = new TrainingData();
        Guid previous = Guid.CreateVersion7(), current = Guid.CreateVersion7();
        data.Set(data.Session(Monday, macrocycleId: previous), data.Squat, 100, 10, 8);
        data.Set(data.Session(Monday.AddDays(1), macrocycleId: previous), data.Bench, 100, 10, 8);
        data.Set(data.Session(Monday.AddDays(7), macrocycleId: current), data.Bench, 100, 10, 7);    // 143.3
        // Act
        var exercises = await new GetExercisesProgressQueryHandler(data.Store())
            .HandleAsync(new GetExercisesProgressQuery(data.UserId, MarksMacrocycleId: current));
        // Assert: no comparison inside the macrocycle; the squat is listed without marks but keeps its last date
        Assert.Equal([data.Bench, data.Squat], exercises.Select(e => e.ExerciseId));
        Assert.Equal((1, 143.3m, (decimal?)null), (exercises[0].Sessions, exercises[0].LastEstimatedOneRepMax, exercises[0].Trend));
        Assert.Equal((0, (decimal?)null, Monday), (exercises[1].Sessions, exercises[1].LastEstimatedOneRepMax, exercises[1].LastPerformedAt));
    }

    [Fact]
    public async Task ExerciseProgress_OfAMacrocycle_OnlyItsSessions()
    {
        // Arrange
        var data = new TrainingData();
        Guid previous = Guid.CreateVersion7(), current = Guid.CreateVersion7();
        data.Set(data.Session(Monday, macrocycleId: previous), data.Bench, 100, 10, 8);
        data.Set(data.Session(Monday.AddDays(7), macrocycleId: current), data.Bench, 105, 10, 8);
        var handler = new GetExerciseProgressQueryHandler(data.Store());
        // Act
        var inCurrent = await handler.HandleAsync(new GetExerciseProgressQuery(data.UserId, data.Bench, current));
        var inOther = await handler.HandleAsync(new GetExerciseProgressQuery(data.UserId, data.Bench, Guid.CreateVersion7()));
        // Assert: performed, but not in that macrocycle → empty, not null
        Assert.Equal([147m], inCurrent!.Progression.Select(p => p.EstimatedOneRepMax));
        Assert.Equal([Monday.AddDays(7)], inCurrent.RecentSessions.Select(s => s.PerformedAt));
        Assert.NotNull(inOther);
        Assert.Equal("Press banca", inOther.Name);
        Assert.Empty(inOther.Progression);
        Assert.Empty(inOther.RecentSessions);
    }

    [Fact]
    public async Task ExerciseProgress_OfAnExerciseTheUserNeverDid_IsNull()
    {
        // Arrange: another user did it
        var data = new TrainingData();
        data.Set(data.Session(Monday), data.Bench, 100, 10, 8);
        // Act
        var progress = await new GetExerciseProgressQueryHandler(data.Store()).HandleAsync(new GetExerciseProgressQuery(Guid.CreateVersion7(), data.Bench));
        // Assert
        Assert.Null(progress);
    }

    // ---------------------------------------------------------------- Locations

    [Fact]
    public async Task SessionFinished_WithLocation_StoresLocationOnProjection()
    {
        var store = new InMemoryTrainingProjectionStore();
        Guid sessionId = Guid.CreateVersion7(), userId = Guid.CreateVersion7(), locationId = Guid.CreateVersion7();
        var @event = new TrainingSessionFinishedIntegrationEvent(
            sessionId, userId, Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), 1, "Push A",
            Monday, Monday.AddHours(1), 8, 7, 3, [Set(Guid.CreateVersion7(), 1, 10)], Monday.AddHours(1),
            locationId, "Soria");

        await new TrainingSessionProjector(store).HandleAsync(@event);

        var session = Assert.Single(store.Sessions.Values);
        Assert.Equal(locationId, session.LocationId);
        Assert.Equal("Soria", session.LocationName);
    }

    [Fact]
    public async Task LocationRenamed_UpdatesOnlyMatchingUserAndLocation()
    {
        var store = new InMemoryTrainingProjectionStore();
        Guid userId = Guid.CreateVersion7(), otherUserId = Guid.CreateVersion7(), soriaId = Guid.CreateVersion7(), madridId = Guid.CreateVersion7();
        var soria1 = new TrainingSessionProjection { SessionId = Guid.CreateVersion7(), UserId = userId, LocationId = soriaId, LocationName = "Soria", StartedAt = Monday };
        var madrid1 = new TrainingSessionProjection { SessionId = Guid.CreateVersion7(), UserId = userId, LocationId = madridId, LocationName = "Madrid", StartedAt = Monday.AddDays(1) };
        var otherUserSession = new TrainingSessionProjection { SessionId = Guid.CreateVersion7(), UserId = otherUserId, LocationId = soriaId, LocationName = "Soria", StartedAt = Monday };
        store.Sessions[soria1.SessionId] = soria1;
        store.Sessions[madrid1.SessionId] = madrid1;
        store.Sessions[otherUserSession.SessionId] = otherUserSession;

        await new TrainingLocationProjector(store).HandleAsync(
            new TrainingLocationRenamedIntegrationEvent(soriaId, userId, "Soria Centro", Monday.AddDays(5)));

        Assert.Equal("Soria Centro", store.Sessions[soria1.SessionId].LocationName);
        Assert.Equal("Madrid", store.Sessions[madrid1.SessionId].LocationName);
        Assert.Equal("Soria", store.Sessions[otherUserSession.SessionId].LocationName);
    }

    [Fact]
    public async Task ExerciseProgress_FilteredByLocation_FiltersPointsButKeepsAllAvailableLocations()
    {
        var data = new TrainingData();
        Guid soria = Guid.CreateVersion7(), madrid = Guid.CreateVersion7();
        data.Set(data.Session(Monday, locationId: null, locationName: null), data.Bench, 90, 10, 8);
        data.Set(data.Session(Monday.AddDays(7), locationId: soria, locationName: "Soria"), data.Bench, 100, 10, 8);
        data.Set(data.Session(Monday.AddDays(14), locationId: madrid, locationName: "Madrid"), data.Bench, 80, 10, 8);
        var handler = new GetExerciseProgressQueryHandler(data.Store());

        var soriaOnly = await handler.HandleAsync(new GetExerciseProgressQuery(data.UserId, data.Bench, LocationId: soria));
        var unassignedOnly = await handler.HandleAsync(new GetExerciseProgressQuery(data.UserId, data.Bench, UnassignedLocation: true));

        Assert.Equal([140m], soriaOnly!.Progression.Select(p => p.EstimatedOneRepMax));
        Assert.Equal("Soria", Assert.Single(soriaOnly.RecentSessions).LocationName);
        Assert.Equal(["Madrid", "Soria"], soriaOnly.Locations!.Select(l => l.Name));
        Assert.True(soriaOnly.HasUnassignedLocation);

        Assert.Equal([126m], unassignedOnly!.Progression.Select(p => p.EstimatedOneRepMax));
        Assert.Null(Assert.Single(unassignedOnly.RecentSessions).LocationId);
        Assert.Equal(2, unassignedOnly.Locations!.Count);
    }

    [Fact]
    public async Task ExercisesProgress_FilteredByLocation_ComputesMarksOnlyForThatLocation()
    {
        var data = new TrainingData();
        Guid soria = Guid.CreateVersion7(), madrid = Guid.CreateVersion7();
        data.Set(data.Session(Monday, locationId: soria, locationName: "Soria"), data.Bench, 100, 10, 8);              // 140
        data.Set(data.Session(Monday.AddDays(7), locationId: madrid, locationName: "Madrid"), data.Bench, 80, 10, 8); // 112
        var handler = new GetExercisesProgressQueryHandler(data.Store());

        var all = await handler.HandleAsync(new GetExercisesProgressQuery(data.UserId));
        var soriaOnly = await handler.HandleAsync(new GetExercisesProgressQuery(data.UserId, LocationId: soria));

        Assert.Equal((2, 112m, "Madrid"), (all[0].Sessions, all[0].LastEstimatedOneRepMax, all[0].LastLocationName));
        Assert.Equal((1, 140m, "Soria"), (soriaOnly[0].Sessions, soriaOnly[0].LastEstimatedOneRepMax, soriaOnly[0].LastLocationName));
    }

    [Fact]
    public async Task DashboardTrainingLocations_ReturnsDistinctSortedLocationsAndUnassignedFlag()
    {
        var data = new TrainingData();
        Guid macro1 = Guid.CreateVersion7(), macro2 = Guid.CreateVersion7();
        Guid soria = Guid.CreateVersion7(), madrid = Guid.CreateVersion7();
        data.Session(Monday, macrocycleId: macro1, locationId: null, locationName: null);
        data.Session(Monday.AddDays(7), macrocycleId: macro2, locationId: soria, locationName: "Soria");
        data.Session(Monday.AddDays(14), macrocycleId: macro2, locationId: madrid, locationName: "Madrid");
        data.Session(Monday.AddDays(21), macrocycleId: macro2, locationId: soria, locationName: "Soria");
        var handler = new GetDashboardTrainingLocationsQueryHandler(data.Store());

        var all = await handler.HandleAsync(new GetDashboardTrainingLocationsQuery(data.UserId));
        var inMacro2 = await handler.HandleAsync(new GetDashboardTrainingLocationsQuery(data.UserId, macro2));

        Assert.Equal(["Madrid", "Soria"], all.Locations.Select(l => l.Name));
        Assert.True(all.HasUnassigned);
        Assert.Equal(["Madrid", "Soria"], inMacro2.Locations.Select(l => l.Name));
        Assert.False(inMacro2.HasUnassigned);
    }
}
