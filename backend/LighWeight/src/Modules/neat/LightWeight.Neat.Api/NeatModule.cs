namespace LightWeight.Neat.Api;

using System.Security.Claims;
using LightWeight.Neat.Api.DTOs;
using LightWeight.Neat.Application.Commands.Activities.CorrectActivity;
using LightWeight.Neat.Application.Commands.Activities.DeleteActivity;
using LightWeight.Neat.Application.Commands.Activities.LogActivity;
using LightWeight.Neat.Application.Commands.Activities.UndoActivity;
using LightWeight.Neat.Application.Commands.Templates.CreateActivityTemplate;
using LightWeight.Neat.Application.Commands.Templates.DeleteActivityTemplate;
using LightWeight.Neat.Application.Commands.Templates.UpdateActivityTemplate;
using LightWeight.Neat.Application.Queries.GetActivityHistory;
using LightWeight.Neat.Application.Queries.GetActivityTemplates;
using LightWeight.shared.Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

public static class NeatModule
{
    public static IEndpointRouteBuilder MapNeatEndpoints(this IEndpointRouteBuilder app)
    {
        // Every endpoint works on the activities of the authenticated user
        var group = app.MapGroup("/api/neat").RequireAuthorization();

        group.MapGet("/templates", GetTemplates);
        group.MapPost("/templates", CreateTemplate);
        group.MapPut("/templates/{templateId:guid}", UpdateTemplate);
        group.MapDelete("/templates/{templateId:guid}", DeleteTemplate);

        // +1 and -1 of today: there is no date to send, the server sets it
        group.MapPost("/templates/{templateId:guid}/log", LogActivity);
        group.MapDelete("/templates/{templateId:guid}/log", UndoActivity);

        group.MapGet("/activities", GetHistory);
        group.MapPut("/activities/{activityLogId:guid}", CorrectActivity);
        group.MapDelete("/activities/{activityLogId:guid}", DeleteActivity);

        return app;
    }

    private static Guid UserId(HttpContext httpContext)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? throw new UnauthorizedAccessException();
        return Guid.Parse(userId);
    }

    // ---------------------------------------------------------------- Templates

    private static async Task<IResult> GetTemplates(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var templates = await mediator.QueryAsync<GetActivityTemplatesQuery, List<ActivityTemplateResponse>>(
            new GetActivityTemplatesQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(templates);
    }

    private static async Task<IResult> CreateTemplate(ActivityTemplateRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var id = await mediator.SendAsync<CreateActivityTemplateCommand, Guid>(
            new CreateActivityTemplateCommand(UserId(httpContext), request.Name, request.CaloriesPerTime, request.MinutesPerTime, request.Description), ct);
        return TypedResults.Ok(new { id });
    }

    private static async Task<IResult> UpdateTemplate(Guid templateId, ActivityTemplateRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new UpdateActivityTemplateCommand(
            templateId, UserId(httpContext), request.Name, request.CaloriesPerTime, request.MinutesPerTime, request.Description), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> DeleteTemplate(Guid templateId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new DeleteActivityTemplateCommand(templateId, UserId(httpContext)), ct);
        return TypedResults.NoContent();
    }

    // ---------------------------------------------------------------- Today

    private static async Task<IResult> LogActivity(Guid templateId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        int timesToday = await mediator.SendAsync<LogActivityCommand, int>(new LogActivityCommand(templateId, UserId(httpContext)), ct);
        return TypedResults.Ok(new { timesToday });
    }

    private static async Task<IResult> UndoActivity(Guid templateId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        int timesToday = await mediator.SendAsync<UndoActivityCommand, int>(new UndoActivityCommand(templateId, UserId(httpContext)), ct);
        return TypedResults.Ok(new { timesToday });
    }

    // ---------------------------------------------------------------- History

    private static async Task<IResult> GetHistory(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var history = await mediator.QueryAsync<GetActivityHistoryQuery, List<ActivityResponse>>(
            new GetActivityHistoryQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(history);
    }

    private static async Task<IResult> CorrectActivity(Guid activityLogId, CorrectActivityRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new CorrectActivityCommand(
            activityLogId, UserId(httpContext), request.Date, request.Times, request.CaloriesPerTime), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> DeleteActivity(Guid activityLogId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new DeleteActivityCommand(activityLogId, UserId(httpContext)), ct);
        return TypedResults.NoContent();
    }
}
