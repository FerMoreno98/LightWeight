namespace LightWeight.Dashboard.Api;

using LightWeight.Dashboard.Application.Queries.Nutrition.GetNutritionEvolution;
using LightWeight.Dashboard.Application.Calculations.Neat;
using LightWeight.Dashboard.Application.Queries.Neat.GetActivityEvolution;
using System.Security.Claims;
using LightWeight.Dashboard.Application.Commands.RebuildProjections;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetBodyFatEvolution;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetPerimetersEvolution;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetSkinFoldsEvolution;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetWeightEvolution;
using LightWeight.Dashboard.Application.Calculations.Training;
using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.Dashboard.Application.Queries.Training.GetExercisesProgress;
using LightWeight.Dashboard.Application.Queries.Training.GetTrainingSessions;
using LightWeight.Dashboard.Application.Queries.Training.GetTrainingLocations;
using LightWeight.Dashboard.Application.Queries.Training.GetTrainingVolume;
using LightWeight.shared.Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

public static class DashboardModule
{
    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        // Every endpoint works on the projections of the authenticated user
        var group = app.MapGroup("/api/dashboard").RequireAuthorization();

        group.MapPost("/rebuild", RebuildProjections);

        // Whole history for now; a range (?from=&to=, e.g. a macrocycle) will be added to these same routes
        group.MapGet("/bodymetrics/weight", GetWeightEvolution);
        group.MapGet("/bodymetrics/perimeters", GetPerimetersEvolution);
        group.MapGet("/bodymetrics/skinfolds", GetSkinFoldsEvolution);
        group.MapGet("/bodymetrics/body-fat", GetBodyFatEvolution);

        // Training: volume and sessions load/wellbeing (home) and progress per exercise (Progreso)
        group.MapGet("/training/volume", GetTrainingVolume);
        group.MapGet("/training/sessions", GetTrainingSessions);
        group.MapGet("/training/locations", GetTrainingLocations);
        group.MapGet("/training/exercises", GetExercisesProgress);
        group.MapGet("/training/exercises/{exerciseId:guid}", GetExerciseProgress);

        // Nutrition: week by week of the FatSecret diary (Evolución). Per session it comes inside /training/sessions
        group.MapGet("/nutrition/weekly", GetNutritionEvolution);

        // Neat: kcal and times of the logged activities, week by week (Evolución)
        group.MapGet("/activity/weekly", GetActivityEvolution);

        return app;
    }

    private static Guid UserId(HttpContext httpContext)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? throw new UnauthorizedAccessException();
        return Guid.Parse(userId);
    }

    private static async Task<IResult> RebuildProjections(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new RebuildProjectionsCommand(UserId(httpContext)), ct);
        return TypedResults.NoContent();
    }

    // ---------------------------------------------------------------- Nutrition

    private static async Task<IResult> GetNutritionEvolution(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var evolution = await mediator.QueryAsync<GetNutritionEvolutionQuery, NutritionEvolutionResponse>(
            new GetNutritionEvolutionQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(evolution);
    }

    // ---------------------------------------------------------------- Neat

    private static async Task<IResult> GetActivityEvolution(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var weeks = await mediator.QueryAsync<GetActivityEvolutionQuery, List<ActivityWeek>>(
            new GetActivityEvolutionQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(weeks);
    }

    // ---------------------------------------------------------------- BodyMetrics

    private static async Task<IResult> GetWeightEvolution(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var evolution = await mediator.QueryAsync<GetWeightEvolutionQuery, WeightEvolutionResponse>(
            new GetWeightEvolutionQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(evolution);
    }

    private static async Task<IResult> GetPerimetersEvolution(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var evolution = await mediator.QueryAsync<GetPerimetersEvolutionQuery, List<PerimetersPoint>>(
            new GetPerimetersEvolutionQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(evolution);
    }

    private static async Task<IResult> GetSkinFoldsEvolution(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var evolution = await mediator.QueryAsync<GetSkinFoldsEvolutionQuery, List<SkinFoldsPoint>>(
            new GetSkinFoldsEvolutionQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(evolution);
    }

    private static async Task<IResult> GetBodyFatEvolution(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var evolution = await mediator.QueryAsync<GetBodyFatEvolutionQuery, List<BodyFatPoint>>(
            new GetBodyFatEvolutionQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(evolution);
    }

    // ---------------------------------------------------------------- Training

    private static async Task<IResult> GetTrainingVolume(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var volume = await mediator.QueryAsync<GetTrainingVolumeQuery, List<WeeklyVolumePoint>>(
            new GetTrainingVolumeQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(volume);
    }

    /// <param name="macrocycleId">Only the sessions of this macrocycle (absent: the whole history)</param>
    private static async Task<IResult> GetTrainingSessions(Guid? macrocycleId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var sessions = await mediator.QueryAsync<GetTrainingSessionsQuery, List<TrainingSessionSummaryResponse>>(
            new GetTrainingSessionsQuery(UserId(httpContext), macrocycleId), ct);
        return TypedResults.Ok(sessions);
    }

    /// <param name="macrocycleId">Only the locations used in this macrocycle (absent: the whole history)</param>
    private static async Task<IResult> GetTrainingLocations(Guid? macrocycleId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var locations = await mediator.QueryAsync<GetDashboardTrainingLocationsQuery, DashboardTrainingLocationsResponse>(
            new GetDashboardTrainingLocationsQuery(UserId(httpContext), macrocycleId), ct);
        return TypedResults.Ok(locations);
    }

    /// <param name="exercisesMacrocycleId">Only the exercises performed in this macrocycle (absent: all of them)</param>
    /// <param name="marksMacrocycleId">Marks computed only with this macrocycle (absent: the whole history)</param>
    /// <param name="locationId">Marks computed only with sessions at this location</param>
    /// <param name="unassignedLocation">When true, marks computed only with sessions without location</param>
    private static async Task<IResult> GetExercisesProgress(Guid? exercisesMacrocycleId, Guid? marksMacrocycleId, Guid? locationId,
        bool? unassignedLocation, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var exercises = await mediator.QueryAsync<GetExercisesProgressQuery, List<ExerciseProgressSummary>>(
            new GetExercisesProgressQuery(UserId(httpContext), exercisesMacrocycleId, marksMacrocycleId, locationId, unassignedLocation ?? false), ct);
        return TypedResults.Ok(exercises);
    }

    /// <param name="macrocycleId">Only the sessions of this macrocycle (absent: the whole history)</param>
    /// <param name="locationId">Only the sessions at this location</param>
    /// <param name="unassignedLocation">When true, only the sessions without location</param>
    private static async Task<IResult> GetExerciseProgress(Guid exerciseId, Guid? macrocycleId, Guid? locationId, bool? unassignedLocation,
        IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var progress = await mediator.QueryAsync<GetExerciseProgressQuery, ExerciseProgressResponse?>(
            new GetExerciseProgressQuery(UserId(httpContext), exerciseId, macrocycleId, locationId, unassignedLocation ?? false), ct);
        // Not performed by this user (or not existing): the same answer, so no ids of other users can be probed
        return progress is null ? TypedResults.NotFound() : TypedResults.Ok(progress);
    }
}
