using System.ComponentModel;
using System.Text.Json;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpBodyComposition;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpExerciseDetail;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpNutritionHistory;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpOverview;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpStrengthProgress;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpTrainingLoad;
using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Queries.Landmarks.GetVolumeLandmarks;
using LightWeight.Training.Application.Queries.Macrocycles.GetMacrocycleDetail;
using LightWeight.Training.Application.Queries.Macrocycles.GetUserMacrocycles;
using LightWeight.Training.Application.Queries.Mesocycles.GetMesocycleDetail;
using LightWeight.Training.Application.Queries.Microcycles.GetCurrentMicrocycle;
using LightWeight.Training.Application.Queries.Programs.GetUserPrograms;
using LightWeight.Training.Application.Queries.SessionTemplates.GetNumberOfSeriesPerGroupPerSession;
using LightWeight.Training.Application.Queries.SessionTemplates.GetTemplateSessionsFromTrainingTemplate;
using LightWeight.Training.Application.Queries.SetTemplates.GetSetsFromSessionTemplate;
using LightWeight.Training.Application.Queries.TrainingTemplates.GetUserTrainingTemplates;
using ModelContextProtocol.Server;

namespace LightWeight.Mcp.Tools;

[McpServerToolType]
public sealed class LightWeightReadTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>Added to every tool that returns sets per muscle, because published landmarks usually count only direct sets</summary>
    private const string VolumeCountingNote =
        " Volume counting: each set adds 1 full set to every muscle group it is aimed at, primary or secondary alike (a bench press " +
        "aimed at chest and triceps adds 1 to both), so these totals mix direct and indirect sets. Do not compare them as they are with " +
        "volume landmarks (MV/MEV/MAV/MRV) that only count direct sets: they overstate muscles that also work as secondary, such as triceps, biceps or front delts.";

    private readonly IMediator _mediator;
    private readonly CurrentMcpUser _currentUser;

    public LightWeightReadTools(IMediator mediator, CurrentMcpUser currentUser)
    {
        _mediator = mediator;
        _currentUser = currentUser;
    }

    [McpServerTool(Name = "get_overview", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns a cross-domain snapshot of the user's recent progress: active training cycle (macrocycle stage Bulk/Cut/Maintenance, " +
        "active mesocycle with injuries/motivation/comments, current microcycle week and volume landmark), weekly body weight trend " +
        "(kg/week and %/week), latest waist (cm) and latest body fat % (with source such as SkinFolds/PhotoAi/Bioimpedance/Dexa/Manual and optional reliability score), " +
        "recent nutrition averages (kcal and protein g/kg), " +
        "training load/RPE/wellbeing averages, available training locations, top improving vs flat/regressing exercises in the active " +
        "macrocycle, and overall data coverage dates. Call this first to orient before drilling into specific metrics.")]
    public async Task<string> GetOverviewAsync(
        [Description("Lookback window in weeks (default 8, clamped to 1..24).")] int weeks = 8,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserId();

        List<GetUserMacrocyclesResponse> macrocycles = await _mediator
            .QueryAsync<GetUserMacrocyclesQuery, List<GetUserMacrocyclesResponse>>(
                new GetUserMacrocyclesQuery(userId), cancellationToken);
        GetUserMacrocyclesResponse? activeMacro = macrocycles.FirstOrDefault(m => m.FinishedAt is null);

        GetCurrentMicrocycleResponse currentMicro = await _mediator
            .QueryAsync<GetCurrentMicrocycleQuery, GetCurrentMicrocycleResponse>(
                new GetCurrentMicrocycleQuery(userId), cancellationToken);

        GetMesocycleDetailResponse? activeMeso = currentMicro.MesocycleId is { } mesoId
            ? await _mediator.QueryAsync<GetMesocycleDetailQuery, GetMesocycleDetailResponse>(
                new GetMesocycleDetailQuery(mesoId, userId), cancellationToken)
            : null;

        McpOverviewResponse dashboard = await _mediator
            .QueryAsync<GetMcpOverviewQuery, McpOverviewResponse>(
                new GetMcpOverviewQuery(userId, weeks, activeMacro?.Id), cancellationToken);

        MesocycleTemplateResponse? activeTemplate = activeMeso is not null && currentMicro.Microcycle is not null
            ? activeMeso.AvailableTemplates.FirstOrDefault(t => t.Id == currentMicro.Microcycle.TrainingTemplateId)
            : null;

        var payload = new
        {
            ActiveCycle = activeMacro is null
                ? null
                : new
                {
                    Status = currentMicro.Status,
                    Macrocycle = new
                    {
                        activeMacro.Id,
                        activeMacro.Stage,
                        activeMacro.StartedAt,
                        activeMacro.Comments,
                        activeMacro.MesocyclesCount
                    },
                    Mesocycle = activeMeso is null
                        ? null
                        : new
                        {
                            activeMeso.Id,
                            activeMeso.ProgramName,
                            activeMeso.StartedAt,
                            activeMeso.MotivationLevel,
                            activeMeso.Injuries,
                            activeMeso.Comments,
                            WeeksCompleted = activeMeso.Microcycles.Count(w => w.FinishedAt is not null),
                            TotalWeeksStarted = activeMeso.Microcycles.Count
                        },
                    CurrentWeek = currentMicro.Microcycle is null
                        ? null
                        : new
                        {
                            currentMicro.Microcycle.WeekNumber,
                            currentMicro.Microcycle.StartedAt,
                            currentMicro.Microcycle.TemplateName,
                            currentMicro.Microcycle.DurationInDays,
                            VolumeLandmark = activeTemplate?.VolumeLandmark,
                            TrainingDistribution = activeTemplate?.TrainingDistribution,
                            SessionsFinishedThisWeek = currentMicro.TrainingSessions.Count(s => s.FinishedAt is not null)
                        }
                },
            dashboard.WindowWeeks,
            dashboard.Body,
            dashboard.Nutrition,
            dashboard.Training,
            dashboard.Strength,
            dashboard.DataCoverage
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    [McpServerTool(Name = "get_training_cycles", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns the user's macrocycles (active first, then most recent finished) along with their mesocycles, " +
        "training stage (Bulk/Cut/Maintenance), program names, injuries, motivation levels, comments and week counts. " +
        "Useful to compare the current phase against previous cycles or obtain a macrocycleId for filtering.")]
    public async Task<string> GetTrainingCyclesAsync(
        [Description("Maximum number of macrocycles to return (default 5, clamped to 1..10).")] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserId();
        int clampedLimit = Math.Clamp(limit, 1, 10);

        List<GetUserMacrocyclesResponse> macrocycles = await _mediator
            .QueryAsync<GetUserMacrocyclesQuery, List<GetUserMacrocyclesResponse>>(
                new GetUserMacrocyclesQuery(userId), cancellationToken);

        var details = new List<GetMacrocycleDetailResponse>();
        foreach (GetUserMacrocyclesResponse macro in macrocycles.Take(clampedLimit))
        {
            GetMacrocycleDetailResponse detail = await _mediator
                .QueryAsync<GetMacrocycleDetailQuery, GetMacrocycleDetailResponse>(
                    new GetMacrocycleDetailQuery(macro.Id, userId), cancellationToken);
            details.Add(detail);
        }

        return JsonSerializer.Serialize(new { TotalMacrocycles = macrocycles.Count, Macrocycles = details }, JsonOptions);
    }

    [McpServerTool(Name = "get_body_composition", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns weekly body weight averages (kg, Monday-to-Sunday ISO weeks, with weigh-in count and delta vs previous week), " +
        "body perimeter measurements (cm), skinfold measurements (mm, sum of 6 sites, and Yuhasz body fat % when profile sex is set), " +
        "and direct/estimated body fat % measurements (tagged with source such as PhotoAi/Bioimpedance/Dexa/Manual, optional min/max range, " +
        "reliabilityScore 0..100, and notes explaining caveats) within the requested lookback window.")]
    public async Task<string> GetBodyCompositionAsync(
        [Description("Lookback window in weeks (default 12, clamped to 1..52).")] int weeks = 12,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserId();
        McpBodyCompositionResponse result = await _mediator
            .QueryAsync<GetMcpBodyCompositionQuery, McpBodyCompositionResponse>(
                new GetMcpBodyCompositionQuery(userId, weeks), cancellationToken);

        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "get_training_load", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns training sessions within the window with total sets, average RPE, subjective wellbeing (motivation, sleep, DOMS), " +
        "training location, and peri-workout nutrition (previous-day kcal & carbs g/kg, same-day kcal, 7-day average protein g/kg " +
        "requiring at least 4 logged days), alongside weekly set volume per muscle group for each microcycle active in the window." +
        VolumeCountingNote)]
    public async Task<string> GetTrainingLoadAsync(
        [Description("Lookback window in weeks (default 8, clamped to 1..24).")] int weeks = 8,
        [Description("Optional macrocycle ID (GUID) to restrict sessions and volume to a single macrocycle.")] Guid? macrocycleId = null,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserId();
        McpTrainingLoadResponse result = await _mediator
            .QueryAsync<GetMcpTrainingLoadQuery, McpTrainingLoadResponse>(
                new GetMcpTrainingLoadQuery(userId, weeks, macrocycleId), cancellationToken);

        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "get_strength_progress", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Lists exercises performed by the user with estimated 1RM (kg), percentage trend vs the previous comparable session in the " +
        "same rep zone and training location, session count, and available training locations. Marks can vary across gyms/equipment " +
        "(locationId). Use the optional search parameter to find an exerciseId by name before calling get_exercise_detail.")]
    public async Task<string> GetStrengthProgressAsync(
        [Description("Optional case-insensitive substring filter on exercise name (e.g. 'press', 'sentadilla').")] string? search = null,
        [Description("Optional macrocycle ID (GUID) to scope exercises and marks.")] Guid? macrocycleId = null,
        [Description("Optional training location ID (GUID) to compute marks only at that gym/location (ignored if unassignedLocation is true).")] Guid? locationId = null,
        [Description("When true, computes marks only from sessions without an assigned training location.")] bool unassignedLocation = false,
        [Description("Maximum number of exercises returned (default 30, clamped to 1..100).")] int limit = 30,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserId();
        McpStrengthProgressResponse result = await _mediator
            .QueryAsync<GetMcpStrengthProgressQuery, McpStrengthProgressResponse>(
                new GetMcpStrengthProgressQuery(userId, search, macrocycleId, locationId, unassignedLocation, limit),
                cancellationToken);

        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "get_exercise_detail", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns detailed history for a single exercise: estimated 1RM progression (capped to latest 30 points; lowPrecision=true means " +
        "reps + RIR > 15 so the 1RM estimate is less reliable), intra-session fatigue (% drop from 1st to 2nd and 1st to last set by " +
        "rep zone Strength/Hypertrophy/Endurance), and recent sessions with set-by-set weight, reps, RPE and techniques. " +
        "Returns null if the user has never performed this exercise.")]
    public async Task<string> GetExerciseDetailAsync(
        [Description("Exercise ID (GUID), obtained from get_strength_progress or get_overview.")] Guid exerciseId,
        [Description("Optional lookback window in weeks (default 16, clamped to 1..52; pass null for whole history capped to latest 30 points).")] int? weeks = 16,
        [Description("Optional macrocycle ID (GUID) to scope the history.")] Guid? macrocycleId = null,
        [Description("Optional training location ID (GUID) to isolate equipment at a specific gym (ignored if unassignedLocation is true).")] Guid? locationId = null,
        [Description("When true, keeps only sessions without an assigned training location.")] bool unassignedLocation = false,
        [Description("Maximum recent sessions with full set breakdown to return (default 8, clamped to 1..15).")] int recentSessionsLimit = 8,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserId();
        McpExerciseDetailResponse? result = await _mediator
            .QueryAsync<GetMcpExerciseDetailQuery, McpExerciseDetailResponse?>(
                new GetMcpExerciseDetailQuery(userId, exerciseId, weeks, macrocycleId, locationId, unassignedLocation, recentSessionsLimit),
                cancellationToken);

        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "get_nutrition_history", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns weekly food diary averages (Monday-to-Sunday) paired with actual weekly body weight averages (kg). " +
        "Note: weekly calories only average daysLogged (1..7) — weeks with few daysLogged are less reliable. " +
        "weeklyWeightKg is null when no weigh-in occurred that week, whereas proteinPerKg uses that week's weight or the closest earlier weekly average. " +
        "activityWeeks lists the activities the user logged outside training (walking, sports, short exercise breaks): approximateCalories is " +
        "a weekly total estimated by the user, so do not subtract it from the eaten calories; a missing week means nothing was logged, not zero activity.")]
    public async Task<string> GetNutritionHistoryAsync(
        [Description("Lookback window in weeks (default 12, clamped to 1..52).")] int weeks = 12,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserId();
        McpNutritionHistoryResponse result = await _mediator
            .QueryAsync<GetMcpNutritionHistoryQuery, McpNutritionHistoryResponse>(
                new GetMcpNutritionHistoryQuery(userId, weeks), cancellationToken);

        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "get_training_program", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns the user's current training program (or a specific programId) with its planned structure: periodization, " +
        "target muscle groups, every template ordered by progression (with durationInDays, volumeLandmark such as MEV/MAV/MRV, " +
        "trainingDistribution, and total planned weekly sets per muscle group), and each template's sessions with per-session " +
        "planned sets per muscle group. Also lists all availablePrograms so you can inspect another program if needed. " +
        "Note: muscle group names in planned programs are localized (Spanish, e.g. 'Pecho') whereas get_training_load uses enum names (e.g. 'Chest')." +
        VolumeCountingNote)]
    public async Task<string> GetTrainingProgramAsync(
        [Description("Optional program ID (GUID). Omit or pass null to automatically inspect the program of the active mesocycle.")] Guid? programId = null,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserId();

        List<GetUserProgramsResponse> programs = await _mediator
            .QueryAsync<GetUserProgramsQuery, List<GetUserProgramsResponse>>(
                new GetUserProgramsQuery(userId), cancellationToken);

        GetCurrentMicrocycleResponse currentMicro = await _mediator
            .QueryAsync<GetCurrentMicrocycleQuery, GetCurrentMicrocycleResponse>(
                new GetCurrentMicrocycleQuery(userId), cancellationToken);

        Guid? targetProgramId = programId ?? currentMicro.ProgramId;
        GetUserProgramsResponse? targetProgram = targetProgramId is { } id
            ? programs.FirstOrDefault(p => p.Id == id)
            : null;

        Guid? currentWeekTemplateId = currentMicro.Microcycle?.TrainingTemplateId;
        object? programPayload = null;

        if (targetProgram is not null)
        {
            List<GetUserTrainingTemplatesResponse> userTemplates = await _mediator
                .QueryAsync<GetUserTrainingTemplatesQuery, List<GetUserTrainingTemplatesResponse>>(
                    new GetUserTrainingTemplatesQuery(userId), cancellationToken);

            List<GetUserTrainingTemplatesResponse> programTemplates = userTemplates
                .Where(t => t.ProgramId == targetProgram.Id)
                .OrderBy(t => t.Order)
                .ToList();

            var templatePayloads = new List<object>(programTemplates.Count);
            foreach (GetUserTrainingTemplatesResponse template in programTemplates)
            {
                // Ownership of template.Id was already verified via GetUserTrainingTemplatesQuery(userId)
                List<GetTemplateSessionsFromTrainingTemplateResponse> sessions = await _mediator
                    .QueryAsync<GetTemplateSessionsFromTrainingTemplateQuery, List<GetTemplateSessionsFromTrainingTemplateResponse>>(
                        new GetTemplateSessionsFromTrainingTemplateQuery(template.Id, userId), cancellationToken);

                Dictionary<Guid, Dictionary<string, int>> volumeBySession = (await _mediator
                    .QueryAsync<GetNumberOfSeriesPerGroupPerSessionQuery, List<GetNumberOfSeriesPerGroupPerSessionResponse>>(
                        new GetNumberOfSeriesPerGroupPerSessionQuery(template.Id), cancellationToken))
                    .ToDictionary(s => s.SessionId, s => s.Series);

                templatePayloads.Add(new
                {
                    template.Id,
                    template.Name,
                    template.Order,
                    template.DurationInDays,
                    template.VolumeLandmark,
                    template.TrainingDistribution,
                    IsCurrentWeekTemplate = currentWeekTemplateId == template.Id,
                    PlannedVolumeByMuscle = template.TotalVolume,
                    Sessions = sessions.Select(s => new
                    {
                        s.Id,
                        s.Name,
                        s.SetsCount,
                        s.ExercisesCount,
                        PlannedVolumeByMuscle = volumeBySession.GetValueOrDefault(s.Id, [])
                    }).ToList()
                });
            }

            programPayload = new
            {
                targetProgram.Id,
                targetProgram.Name,
                targetProgram.Periodization,
                targetProgram.AimMuscleGroups,
                IsActive = currentMicro.ProgramId == targetProgram.Id,
                Templates = templatePayloads
            };
        }

        var payload = new
        {
            ActiveProgramId = currentMicro.ProgramId,
            CurrentWeekTemplateId = currentWeekTemplateId,
            Program = programPayload,
            AvailablePrograms = programs.Select(p => new
            {
                p.Id,
                p.Name,
                p.Periodization,
                p.TrainingTemplatesCount,
                IsActive = currentMicro.ProgramId == p.Id
            }).ToList()
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    [McpServerTool(Name = "get_volume_landmarks", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns Mike Israetel's (Renaissance Periodization) published volume landmarks per muscle group, as min-max ranges of DIRECT sets per week: " +
        "MV (maintenance), MEV (minimum effective), MAV (most productive range) and MRV (maximum recoverable). priorityMAV/priorityMRV only apply to a " +
        "muscle the user prioritizes while clearly reducing the others. Only count sets where the muscle is the prime mover; indirect work is already " +
        "discounted in these numbers. " +
        "They are averages for intermediate and advanced lifters. A beginner needs substantially less volume: if the user looks like one (short " +
        "training history, or they say so), recommend starting at or below the low end of MEV and progressing slowly; if you can't tell, ask. " +
        "They are a starting point, not limits: when the user's own history (progress, fatigue, recovery) disagrees, trust the history and explain why. " +
        "musclesWithoutLandmarks lists the groups with no published values: do not invent them.")]
    public async Task<string> GetVolumeLandmarksAsync(CancellationToken cancellationToken = default)
    {
        GetVolumeLandmarksResponse result = await _mediator
            .QueryAsync<GetVolumeLandmarksQuery, GetVolumeLandmarksResponse>(
                new GetVolumeLandmarksQuery(), cancellationToken);

        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "get_template_detail", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns the complete set-by-set prescription of a training template (defaults to the active week's template if trainingTemplateId is omitted): " +
        "planned weekly volume by muscle group, and each session with its ordered planned sets (exerciseId, exerciseName, repetitionRangeMin/Max, " +
        "expectedRPE, advanced technique, superSetGroupId, and aimMuscleGroups). Returns null when no template matches or no week is active." +
        VolumeCountingNote)]
    public async Task<string> GetTemplateDetailAsync(
        [Description("Optional training template ID (GUID) obtained from get_training_program. Omit or pass null to inspect the active week's template.")] Guid? trainingTemplateId = null,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserId();

        GetCurrentMicrocycleResponse currentMicro = await _mediator
            .QueryAsync<GetCurrentMicrocycleQuery, GetCurrentMicrocycleResponse>(
                new GetCurrentMicrocycleQuery(userId), cancellationToken);

        Guid? currentWeekTemplateId = currentMicro.Microcycle?.TrainingTemplateId;
        Guid? targetTemplateId = trainingTemplateId ?? currentWeekTemplateId;
        if (targetTemplateId is null)
            return JsonSerializer.Serialize<object?>(null, JsonOptions);

        List<GetUserTrainingTemplatesResponse> userTemplates = await _mediator
            .QueryAsync<GetUserTrainingTemplatesQuery, List<GetUserTrainingTemplatesResponse>>(
                new GetUserTrainingTemplatesQuery(userId), cancellationToken);

        GetUserTrainingTemplatesResponse? template = userTemplates.FirstOrDefault(t => t.Id == targetTemplateId.Value);
        if (template is null)
            return JsonSerializer.Serialize<object?>(null, JsonOptions);

        List<GetTemplateSessionsFromTrainingTemplateResponse> sessions = await _mediator
            .QueryAsync<GetTemplateSessionsFromTrainingTemplateQuery, List<GetTemplateSessionsFromTrainingTemplateResponse>>(
                new GetTemplateSessionsFromTrainingTemplateQuery(template.Id, userId), cancellationToken);

        Dictionary<Guid, Dictionary<string, int>> volumeBySession = (await _mediator
            .QueryAsync<GetNumberOfSeriesPerGroupPerSessionQuery, List<GetNumberOfSeriesPerGroupPerSessionResponse>>(
                new GetNumberOfSeriesPerGroupPerSessionQuery(template.Id), cancellationToken))
            .ToDictionary(s => s.SessionId, s => s.Series);

        var sessionPayloads = new List<object>(sessions.Count);
        foreach (GetTemplateSessionsFromTrainingTemplateResponse session in sessions)
        {
            List<GetSetsFromSessionTemplateResponse> sets = await _mediator
                .QueryAsync<GetSetsFromSessionTemplateQuery, List<GetSetsFromSessionTemplateResponse>>(
                    new GetSetsFromSessionTemplateQuery(session.Id, template.Id, userId), cancellationToken);

            sessionPayloads.Add(new
            {
                session.Id,
                session.Name,
                session.SetsCount,
                session.ExercisesCount,
                PlannedVolumeByMuscle = volumeBySession.GetValueOrDefault(session.Id, []),
                Sets = sets.Select((s, index) => new
                {
                    Order = index + 1,
                    s.ExerciseId,
                    s.ExerciseName,
                    s.RepetitionRangeMin,
                    s.RepetitionRangeMax,
                    s.ExpectedRPE,
                    s.Technique,
                    s.SuperSetGroupId,
                    s.AimMuscleGroups
                }).ToList()
            });
        }

        var payload = new
        {
            template.Id,
            template.Name,
            template.ProgramId,
            template.ProgramName,
            template.Order,
            template.DurationInDays,
            template.VolumeLandmark,
            template.TrainingDistribution,
            IsCurrentWeekTemplate = currentWeekTemplateId == template.Id,
            PlannedVolumeByMuscle = template.TotalVolume,
            Sessions = sessionPayloads
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }
}
