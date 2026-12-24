using LightWeight.Dashboard.Application.Projections.BodyMetrics;
using LightWeight.Dashboard.Application.Projections.UserProfile;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpBodyComposition;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpExerciseDetail;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpNutritionHistory;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpOverview;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpStrengthProgress;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpTrainingLoad;
using LightWeight.Dashboard.UnitTests.Fakes;
using LightWeight.shared.Types;
using NSubstitute;

namespace LightWeight.Dashboard.UnitTests.Application;

public class McpQueriesTests
{
    private static readonly DateTime Now = new(2026, 11, 22, 12, 0, 0, DateTimeKind.Utc); // Sunday

    private static IClock FixedClock(DateTime utcNow)
    {
        var clock = Substitute.For<IClock>();
        clock.UtcNow.Returns(utcNow);
        return clock;
    }

    private static void AddWeight(InMemoryBodyMetricsProjectionStore store, Guid userId, DateTime at, decimal kg)
    {
        Guid id = Guid.CreateVersion7();
        store.Weights[id] = new WeightProjection { MeasurementId = id, UserId = userId, MeasuredAt = at, Weight = kg };
    }

    private static void AddWaist(InMemoryBodyMetricsProjectionStore store, Guid userId, DateTime at, decimal waistCm)
    {
        Guid id = Guid.CreateVersion7();
        store.Perimeters[id] = new PerimetersProjection { MeasurementId = id, UserId = userId, MeasuredAt = at, Waist = waistCm };
    }

    private static void AddSkinFolds(InMemoryBodyMetricsProjectionStore store, Guid userId, DateTime at, decimal summatory)
    {
        Guid id = Guid.CreateVersion7();
        store.SkinFolds[id] = new SkinFoldsProjection
        {
            MeasurementId = id,
            UserId = userId,
            MeasuredAt = at,
            Abdominal = summatory / 6m,
            Suprailiac = summatory / 6m,
            Tricipital = summatory / 6m,
            Subscapular = summatory / 6m,
            Thigh = summatory / 6m,
            Calf = summatory / 6m,
            Summatory = summatory
        };
    }

    private static void AddBodyFat(
        InMemoryBodyMetricsProjectionStore store,
        Guid userId,
        DateTime at,
        decimal percentage,
        string source = "PhotoAi",
        decimal? min = null,
        decimal? max = null,
        int? reliabilityScore = null,
        string? notes = null)
    {
        Guid id = Guid.CreateVersion7();
        store.BodyFat[id] = new BodyFatProjection
        {
            MeasurementId = id,
            UserId = userId,
            MeasuredAt = at,
            Percentage = percentage,
            Source = source,
            MinPercentage = min,
            MaxPercentage = max,
            ReliabilityScore = reliabilityScore,
            Notes = notes
        };
    }

    // ---------------------------------------------------------------- Overview

    [Fact]
    public async Task Overview_EmptyUser_ReturnsCleanEmptySnapshotAndClampsWeeks()
    {
        var handler = new GetMcpOverviewQueryHandler(
            new InMemoryBodyMetricsProjectionStore(),
            new InMemoryTrainingProjectionStore(),
            new InMemoryNutritionProjectionStore(),
            new InMemoryUserProfileProjectionStore(),
            FixedClock(Now));

        McpOverviewResponse response = await handler.HandleAsync(new GetMcpOverviewQuery(Guid.CreateVersion7(), Weeks: 99));

        Assert.Equal(GetMcpOverviewQueryHandler.MaxWeeks, response.WindowWeeks);
        Assert.Null(response.Body.LatestWeeklyWeightKg);
        Assert.Null(response.Body.WeeklyWeightChangeKg);
        Assert.Null(response.Nutrition.AverageCaloriesAllTime);
        Assert.Equal(0, response.Training.SessionsInWindow);
        Assert.Empty(response.Strength.Improving);
        Assert.Empty(response.Strength.NeedsAttention);
        Assert.Null(response.DataCoverage.FirstWeightAt);
        Assert.Null(response.DataCoverage.FirstSessionAt);
        Assert.Null(response.DataCoverage.FirstNutritionDay);
    }

    [Fact]
    public async Task Overview_EmptyUserId_Throws()
    {
        var handler = new GetMcpOverviewQueryHandler(
            new InMemoryBodyMetricsProjectionStore(),
            new InMemoryTrainingProjectionStore(),
            new InMemoryNutritionProjectionStore(),
            new InMemoryUserProfileProjectionStore(),
            FixedClock(Now));

        await Assert.ThrowsAsync<ArgumentException>(() => handler.HandleAsync(new GetMcpOverviewQuery(Guid.Empty)));
    }

    [Fact]
    public async Task Overview_ComputesBodyRateNutritionLoadHighlightsAndCoverage()
    {
        var data = new TrainingData();
        Guid userId = data.UserId;
        Guid activeMacro = Guid.CreateVersion7();
        Guid oldMacro = Guid.CreateVersion7();
        Guid gymId = Guid.CreateVersion7();

        var bodyStore = new InMemoryBodyMetricsProjectionStore();
        // Old weight outside 4-week window (still visible in DataCoverage)
        AddWeight(bodyStore, userId, new DateTime(2026, 8, 3, 8, 0, 0, DateTimeKind.Utc), 85m);
        // Inside 4-week window (cutoff ~ Oct 25 -> week of Oct 19 is before, weeks of Oct 26 and Nov 16 are inside)
        AddWeight(bodyStore, userId, new DateTime(2026, 10, 27, 8, 0, 0, DateTimeKind.Utc), 82m);
        AddWeight(bodyStore, userId, new DateTime(2026, 11, 17, 8, 0, 0, DateTimeKind.Utc), 80.5m);
        AddWaist(bodyStore, userId, new DateTime(2026, 11, 15, 8, 0, 0, DateTimeKind.Utc), 82.5m);
        AddSkinFolds(bodyStore, userId, new DateTime(2026, 11, 15, 8, 0, 0, DateTimeKind.Utc), 60m);

        var profiles = new InMemoryUserProfileProjectionStore();
        profiles.Profiles[userId] = new UserProfileProjection { UserId = userId, Sex = "Male" };

        var nutritionStore = new InMemoryNutritionProjectionStore();
        nutritionStore.Add(userId, new DateOnly(2026, 9, 1), 2800m, protein: 160m); // outside window
        nutritionStore.Add(userId, new DateOnly(2026, 11, 18), 2200m, protein: 161m); // inside window
        nutritionStore.Add(userId, new DateOnly(2026, 11, 19), 2400m, protein: 161m); // inside window

        // Old macrocycle session (outside window and outside activeMacro)
        var oldSession = data.Session(new DateTime(2026, 8, 10, 18, 0, 0, DateTimeKind.Utc), macrocycleId: oldMacro, motivation: 4, sleep: 4, doms: 8);
        data.Set(oldSession, data.Bench, 70m, 8, 8m);

        // Two sessions in active macrocycle and window: Bench improves (+), Squat regresses (-)
        var s1 = data.Session(new DateTime(2026, 11, 10, 18, 0, 0, DateTimeKind.Utc), macrocycleId: activeMacro, motivation: 8, sleep: 7, doms: 4, locationId: gymId, locationName: "Gimnasio");
        data.Set(s1, data.Bench, 80m, 8, 8m);
        data.Set(s1, data.Squat, 120m, 8, 8m);

        var s2 = data.Session(new DateTime(2026, 11, 17, 18, 0, 0, DateTimeKind.Utc), macrocycleId: activeMacro, motivation: 6, sleep: 9, doms: 2, locationId: gymId, locationName: "Gimnasio");
        data.Set(s2, data.Bench, 85m, 8, 8m);
        data.Set(s2, data.Squat, 115m, 8, 8m);

        var handler = new GetMcpOverviewQueryHandler(bodyStore, data.Store(), nutritionStore, profiles, FixedClock(Now));

        McpOverviewResponse response = await handler.HandleAsync(new GetMcpOverviewQuery(userId, Weeks: 4, ActiveMacrocycleId: activeMacro));

        Assert.Equal(4, response.WindowWeeks);
        // Body: 82.0 -> 80.5 over 3 weeks = -0.50 kg/week (-0.61%/week)
        Assert.Equal(80.5m, response.Body.LatestWeeklyWeightKg);
        Assert.Equal(new DateOnly(2026, 11, 16), response.Body.LatestWeightWeekStart);
        Assert.Equal(-0.5m, response.Body.WeeklyWeightChangeKg);
        Assert.Equal(-0.61m, response.Body.WeeklyWeightChangePercent);
        Assert.Equal(2, response.Body.WeightWeeksInWindow);
        Assert.Equal(82.5m, response.Body.LatestWaistCm);
        Assert.NotNull(response.Body.LatestEstimatedBodyFatPercent);
        Assert.Equal("SkinFolds", response.Body.LatestBodyFatSource);
        Assert.Null(response.Body.LatestBodyFatReliabilityScore);

        // Nutrition
        Assert.Equal(2, response.Nutrition.DaysLoggedInWindow);
        Assert.Equal(2300m, response.Nutrition.AverageCaloriesInWindow);
        Assert.Equal(2300m, response.Nutrition.AverageCaloriesLast28Days);
        Assert.Equal(2m, response.Nutrition.AverageProteinPerKgInWindow);

        // Training
        Assert.Equal(2, response.Training.SessionsInWindow);
        Assert.Equal(2m, response.Training.AverageSetsPerSession);
        Assert.Equal(8m, response.Training.AverageRpe);
        Assert.Equal(7m, response.Training.AverageMotivation);
        Assert.Equal(8m, response.Training.AverageSleep);
        Assert.Equal(3m, response.Training.AverageDoms);
        Assert.Single(response.Training.Locations);
        Assert.True(response.Training.HasUnassignedLocation);

        // Strength highlights
        Assert.Equal(data.Bench, Assert.Single(response.Strength.Improving).ExerciseId);
        Assert.Equal(data.Squat, Assert.Single(response.Strength.NeedsAttention).ExerciseId);

        // Data coverage includes the old points outside the window
        Assert.Equal(new DateTime(2026, 8, 3, 8, 0, 0, DateTimeKind.Utc), response.DataCoverage.FirstWeightAt);
        Assert.Equal(new DateTime(2026, 8, 10, 18, 0, 0, DateTimeKind.Utc), response.DataCoverage.FirstSessionAt);
        Assert.Equal(new DateOnly(2026, 9, 1), response.DataCoverage.FirstNutritionDay);
    }

    // ---------------------------------------------------------------- Body composition

    [Fact]
    public async Task BodyComposition_FiltersWindowAndPreservesBoundaryWeightDelta()
    {
        Guid userId = Guid.CreateVersion7();
        var bodyStore = new InMemoryBodyMetricsProjectionStore();
        // Week before the 2-week window (cutoff = Nov 8 -> week start Nov 2; Oct 26 is before window)
        AddWeight(bodyStore, userId, new DateTime(2026, 10, 27, 8, 0, 0, DateTimeKind.Utc), 82m);
        // Weeks inside window
        AddWeight(bodyStore, userId, new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc), 81m);
        AddWeight(bodyStore, userId, new DateTime(2026, 11, 17, 8, 0, 0, DateTimeKind.Utc), 80.2m);
        AddWeight(bodyStore, userId, new DateTime(2026, 11, 19, 8, 0, 0, DateTimeKind.Utc), 80.6m);

        AddWaist(bodyStore, userId, new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc), 85m); // outside
        AddWaist(bodyStore, userId, new DateTime(2026, 11, 15, 8, 0, 0, DateTimeKind.Utc), 83m); // inside

        AddSkinFolds(bodyStore, userId, new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc), 70m); // outside
        AddSkinFolds(bodyStore, userId, new DateTime(2026, 11, 15, 8, 0, 0, DateTimeKind.Utc), 60m); // inside

        var profiles = new InMemoryUserProfileProjectionStore();
        profiles.Profiles[userId] = new UserProfileProjection { UserId = userId, Sex = "Male" };

        var handler = new GetMcpBodyCompositionQueryHandler(bodyStore, profiles, FixedClock(Now));

        McpBodyCompositionResponse response = await handler.HandleAsync(new GetMcpBodyCompositionQuery(userId, Weeks: 2));

        Assert.Equal(2, response.WindowWeeks);
        Assert.Equal(2, response.WeeklyWeights.Count);
        // First week inside window still has delta against the immediately preceding week (81 - 82 = -1)
        Assert.Equal(new DateOnly(2026, 11, 9), response.WeeklyWeights[0].WeekStart);
        Assert.Equal(-1m, response.WeeklyWeights[0].DeltaFromPreviousWeekKg);
        Assert.Equal(new DateOnly(2026, 11, 16), response.WeeklyWeights[1].WeekStart);
        Assert.Equal(80.4m, response.WeeklyWeights[1].AverageKg);
        Assert.Equal(2, response.WeeklyWeights[1].WeighInsCount);
        Assert.Equal(-0.6m, response.WeeklyWeights[1].DeltaFromPreviousWeekKg);

        Assert.Equal(83m, Assert.Single(response.Perimeters).Waist);
        Assert.NotNull(Assert.Single(response.SkinFolds).FatPercentage);
        Assert.Empty(response.BodyFat);
    }

    [Fact]
    public async Task BodyComposition_ReturnsWindowBodyFatWithSourceRangeReliabilityAndNotes()
    {
        Guid userId = Guid.CreateVersion7();
        var bodyStore = new InMemoryBodyMetricsProjectionStore();
        AddBodyFat(bodyStore, userId, new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc), 17m, "PhotoAi", 15m, 19m, 70, "Fuera de ventana");
        AddBodyFat(bodyStore, userId, new DateTime(2026, 11, 18, 8, 0, 0, DateTimeKind.Utc), 15.2m, "PhotoAi", 13.5m, 17.0m, 76, "Espejo distinto al anterior");

        var handler = new GetMcpBodyCompositionQueryHandler(bodyStore, new InMemoryUserProfileProjectionStore(), FixedClock(Now));

        McpBodyCompositionResponse response = await handler.HandleAsync(new GetMcpBodyCompositionQuery(userId, Weeks: 2));

        var entry = Assert.Single(response.BodyFat);
        Assert.Equal(15.2m, entry.Percentage);
        Assert.Equal("PhotoAi", entry.Source);
        Assert.Equal(13.5m, entry.MinPercentage);
        Assert.Equal(17.0m, entry.MaxPercentage);
        Assert.Equal(76, entry.ReliabilityScore);
        Assert.Equal("Espejo distinto al anterior", entry.Notes);
    }

    [Fact]
    public async Task Overview_PrefersMostRecentBodyFatAcrossSkinFoldsAndDirectMeasurements()
    {
        Guid userId = Guid.CreateVersion7();
        var bodyStore = new InMemoryBodyMetricsProjectionStore();
        var profiles = new InMemoryUserProfileProjectionStore();
        profiles.Profiles[userId] = new UserProfileProjection { UserId = userId, Sex = "Male" };

        // Older skinfold estimate, newer PhotoAi estimate
        AddSkinFolds(bodyStore, userId, new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc), 80m);
        DateTime photoAt = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);
        AddBodyFat(bodyStore, userId, photoAt, 14.8m, "PhotoAi", 13.5m, 16.0m, 81, "Buena luz");

        var handler = new GetMcpOverviewQueryHandler(
            bodyStore,
            new InMemoryTrainingProjectionStore(),
            new InMemoryNutritionProjectionStore(),
            profiles,
            FixedClock(Now));

        McpOverviewResponse response = await handler.HandleAsync(new GetMcpOverviewQuery(userId, Weeks: 4));

        Assert.Equal(14.8m, response.Body.LatestEstimatedBodyFatPercent);
        Assert.Equal(photoAt, response.Body.LatestBodyFatAt);
        Assert.Equal("PhotoAi", response.Body.LatestBodyFatSource);
        Assert.Equal(81, response.Body.LatestBodyFatReliabilityScore);
    }

    // ---------------------------------------------------------------- Training load

    [Fact]
    public async Task TrainingLoad_FiltersWindowPreservesFullBoundaryMicrocycleVolumeAndAttachesNutrition()
    {
        var data = new TrainingData();
        Guid userId = data.UserId;
        Guid boundaryMicrocycle = Guid.CreateVersion7();
        Guid oldMicrocycle = Guid.CreateVersion7();

        // Cutoff for 1 week from Nov 22 12:00 is Nov 15 12:00
        var oldSession = data.Session(new DateTime(2026, 11, 1, 18, 0, 0, DateTimeKind.Utc), microcycleId: oldMicrocycle, week: 1);
        data.Set(oldSession, data.Bench, 80m, 8, 8m, plannedMuscles: ["Chest"]);

        // Boundary microcycle: session A before cutoff, session B inside window
        var boundaryEarly = data.Session(new DateTime(2026, 11, 13, 18, 0, 0, DateTimeKind.Utc), microcycleId: boundaryMicrocycle, week: 2);
        data.Set(boundaryEarly, data.Bench, 80m, 8, 8m, plannedMuscles: ["Chest"]);

        var boundaryLate = data.Session(new DateTime(2026, 11, 18, 18, 0, 0, DateTimeKind.Utc), microcycleId: boundaryMicrocycle, week: 2);
        data.Set(boundaryLate, data.Bench, 82.5m, 8, 8.5m, plannedMuscles: ["Chest"]);
        data.Set(boundaryLate, data.Bench, 82.5m, 8, 9m, plannedMuscles: ["Chest"]);

        var nutrition = new InMemoryNutritionProjectionStore();
        nutrition.Add(userId, new DateOnly(2026, 11, 17), 2300m, carbohydrate: 240m);
        nutrition.Add(userId, new DateOnly(2026, 11, 18), 2500m);

        var bodyStore = new InMemoryBodyMetricsProjectionStore();
        AddWeight(bodyStore, userId, new DateTime(2026, 11, 17, 8, 0, 0, DateTimeKind.Utc), 80m);

        var handler = new GetMcpTrainingLoadQueryHandler(data.Store(), nutrition, bodyStore, FixedClock(Now));

        McpTrainingLoadResponse response = await handler.HandleAsync(new GetMcpTrainingLoadQuery(userId, Weeks: 1));

        // Only the session inside the window is returned
        var session = Assert.Single(response.Sessions);
        Assert.Equal(boundaryLate.SessionId, session.SessionId);
        Assert.Equal(2, session.TotalSets);
        Assert.NotNull(session.Nutrition);
        Assert.Equal(2300m, session.Nutrition!.PreviousDayCalories);
        Assert.Equal(3m, session.Nutrition.PreviousDayCarbohydratePerKg);

        // Boundary microcycle's weekly volume includes all 3 sets across the full week (1 early + 2 late)
        var weekVolume = Assert.Single(response.WeeklyVolume);
        Assert.Equal(boundaryMicrocycle, weekVolume.MicrocycleId);
        Assert.Equal(3, weekVolume.SetsByMuscle["Chest"]);
    }

    // ---------------------------------------------------------------- Strength progress

    [Fact]
    public async Task StrengthProgress_SupportsSearchLocationAndLimitWithTotalMatchingCount()
    {
        var data = new TrainingData();
        Guid gymA = Guid.CreateVersion7();
        Guid gymB = Guid.CreateVersion7();

        var s1 = data.Session(new DateTime(2026, 11, 10, 18, 0, 0, DateTimeKind.Utc), locationId: gymA, locationName: "Gym A");
        data.Set(s1, data.Bench, 80m, 8, 8m);
        data.Set(s1, data.Squat, 120m, 8, 8m);

        var s2 = data.Session(new DateTime(2026, 11, 17, 18, 0, 0, DateTimeKind.Utc), locationId: gymB, locationName: "Gym B");
        data.Set(s2, data.Bench, 90m, 8, 8m);

        var handler = new GetMcpStrengthProgressQueryHandler(data.Store());

        // Search filter
        McpStrengthProgressResponse searchResp = await handler.HandleAsync(new GetMcpStrengthProgressQuery(data.UserId, Search: "banca"));
        Assert.Equal(1, searchResp.TotalMatchingCount);
        Assert.Equal(data.Bench, Assert.Single(searchResp.Exercises).ExerciseId);
        Assert.Equal(2, searchResp.Locations.Count);

        // Limit + TotalMatchingCount + Location filter
        McpStrengthProgressResponse limitedResp = await handler.HandleAsync(new GetMcpStrengthProgressQuery(data.UserId, LocationId: gymA, Limit: 1));
        Assert.Equal(2, limitedResp.TotalMatchingCount);
        var only = Assert.Single(limitedResp.Exercises);
        Assert.Equal(gymA, only.LastLocationId);
        Assert.Equal(1, only.Sessions);
    }

    // ---------------------------------------------------------------- Exercise detail

    [Fact]
    public async Task ExerciseDetail_NeverPerformedReturnsNull_AndWindowAndLimitsAreRespected()
    {
        var data = new TrainingData();
        Guid gymId = Guid.CreateVersion7();
        var handler = new GetMcpExerciseDetailQueryHandler(data.Store(), FixedClock(Now));

        Assert.Null(await handler.HandleAsync(new GetMcpExerciseDetailQuery(data.UserId, data.Bench)));

        // Build 35 weekly sessions for Bench to test MaxHistoryPoints (30) when Weeks is null
        DateTime start = Now.AddDays(-35 * 7);
        for (int i = 0; i < 35; i++)
        {
            var s = data.Session(start.AddDays(i * 7), locationId: gymId, locationName: "Gym");
            // Long set on the last session (reps 15 + RIR 2 = 17 > 15 -> LowPrecision)
            if (i == 34)
                data.Set(s, data.Bench, 60m, 15, 8m);
            else
            {
                data.Set(s, data.Bench, 80m + i * 0.5m, 8, 8m);
                data.Set(s, data.Bench, 80m + i * 0.5m, 7, 9m);
            }
        }

        handler = new GetMcpExerciseDetailQueryHandler(data.Store(), FixedClock(Now));

        McpExerciseDetailResponse? allCapped = await handler.HandleAsync(
            new GetMcpExerciseDetailQuery(data.UserId, data.Bench, Weeks: null, RecentSessionsLimit: 5));

        Assert.NotNull(allCapped);
        Assert.Null(allCapped!.WindowWeeks);
        Assert.Equal(GetMcpExerciseDetailQueryHandler.MaxHistoryPoints, allCapped.Progression.Count);
        Assert.True(allCapped.Progression[^1].LowPrecision);
        Assert.Equal(5, allCapped.RecentSessions.Count);
        Assert.True(allCapped.RecentSessions[0].PerformedAt > allCapped.RecentSessions[1].PerformedAt);

        // Windowed query: last 4 weeks
        McpExerciseDetailResponse? windowed = await handler.HandleAsync(
            new GetMcpExerciseDetailQuery(data.UserId, data.Bench, Weeks: 4));

        Assert.NotNull(windowed);
        Assert.Equal(4, windowed!.WindowWeeks);
        Assert.True(windowed.Progression.Count <= 5);
    }

    // ---------------------------------------------------------------- Nutrition history

    [Fact]
    public async Task NutritionHistory_FiltersWindowAndDistinguishesActualWeeklyWeightFromCarryOver()
    {
        Guid userId = Guid.CreateVersion7();
        var nutrition = new InMemoryNutritionProjectionStore();
        // Old week outside 2-week window
        nutrition.Add(userId, new DateOnly(2026, 10, 20), 2800m, protein: 160m);
        // Week 1 in window (Nov 9) has weigh-in
        nutrition.Add(userId, new DateOnly(2026, 11, 10), 2400m, protein: 160m);
        // Week 2 in window (Nov 16) has NO weigh-in
        nutrition.Add(userId, new DateOnly(2026, 11, 17), 2200m, protein: 160m);

        var bodyStore = new InMemoryBodyMetricsProjectionStore();
        AddWeight(bodyStore, userId, new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc), 80m);

        var handler = new GetMcpNutritionHistoryQueryHandler(nutrition, bodyStore, new InMemoryActivityProjectionStore(), FixedClock(Now));

        McpNutritionHistoryResponse response = await handler.HandleAsync(new GetMcpNutritionHistoryQuery(userId, Weeks: 2));

        Assert.Equal(2, response.WindowWeeks);
        Assert.Equal(2, response.Weeks.Count);

        // Week of Nov 9: has actual weekly weight
        Assert.Equal(new DateOnly(2026, 11, 9), response.Weeks[0].WeekStart);
        Assert.Equal(80m, response.Weeks[0].WeeklyWeightKg);
        Assert.Equal(2m, response.Weeks[0].ProteinPerKg);

        // Week of Nov 16: no weigh-in that week -> WeeklyWeightKg is null, ProteinPerKg still uses carried-over 80 kg
        Assert.Equal(new DateOnly(2026, 11, 16), response.Weeks[1].WeekStart);
        Assert.Null(response.Weeks[1].WeeklyWeightKg);
        Assert.Equal(2m, response.Weeks[1].ProteinPerKg);
    }

    [Fact]
    public async Task NutritionHistory_CarriesTheWeeksOfActivityApart()
    {
        Guid userId = Guid.CreateVersion7();
        var activity = new InMemoryActivityProjectionStore();
        activity.Add(userId, new DateOnly(2026, 10, 20), 1, 600);  // outside the window
        activity.Add(userId, new DateOnly(2026, 11, 10), 4, 40);
        activity.Add(userId, new DateOnly(2026, 11, 12), 1, 600);

        // Without diary: the activity does not depend on it, nor changes the eaten kcal
        var handler = new GetMcpNutritionHistoryQueryHandler(
            new InMemoryNutritionProjectionStore(), new InMemoryBodyMetricsProjectionStore(), activity, FixedClock(Now));

        McpNutritionHistoryResponse response = await handler.HandleAsync(new GetMcpNutritionHistoryQuery(userId, Weeks: 2));

        Assert.Empty(response.Weeks);
        Assert.Equal(new McpActivityWeek(new DateOnly(2026, 11, 9), 760, 5, 2), Assert.Single(response.ActivityWeeks));
    }
}
