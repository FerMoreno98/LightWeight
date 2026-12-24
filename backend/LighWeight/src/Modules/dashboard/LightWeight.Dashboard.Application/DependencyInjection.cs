using FluentValidation;
using LightWeight.Dashboard.Application.Commands.RebuildProjections;
using LightWeight.Dashboard.Application.Projectors.BodyMetrics;
using LightWeight.Dashboard.Application.Projectors.Nutrition;
using LightWeight.Dashboard.Application.Queries.Nutrition.GetNutritionEvolution;
using LightWeight.shared.Contracts.Nutrition;
using LightWeight.shared.Contracts.Neat;
using LightWeight.Dashboard.Application.Calculations.Neat;
using LightWeight.Dashboard.Application.Projectors.Neat;
using LightWeight.Dashboard.Application.Queries.Neat.GetActivityEvolution;
using LightWeight.Dashboard.Application.Projectors.Training;
using LightWeight.Dashboard.Application.Projectors.UserProfile;
using LightWeight.Dashboard.Application.Calculations.Training;
using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.Dashboard.Application.Queries.Training.GetExercisesProgress;
using LightWeight.Dashboard.Application.Queries.Training.GetTrainingSessions;
using LightWeight.Dashboard.Application.Queries.Training.GetTrainingLocations;
using LightWeight.Dashboard.Application.Queries.Training.GetTrainingVolume;
using LightWeight.shared.Contracts.Training;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetBodyFatEvolution;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetPerimetersEvolution;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetSkinFoldsEvolution;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetWeightEvolution;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpBodyComposition;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpExerciseDetail;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpNutritionHistory;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpOverview;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpStrengthProgress;
using LightWeight.Dashboard.Application.Queries.Mcp.GetMcpTrainingLoad;
using LightWeight.shared.Behavior;
using LightWeight.shared.Contracts.BodyMetrics;
using LightWeight.shared.Contracts.UserProfile;
using LightWeight.shared.Mediator;
using LightWeight.shared.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LightWeight.Dashboard.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddDashboardApplication(this IServiceCollection services)
    {
        // Shared by every module: only registered if another module has not done it yet,
        // otherwise the validation pipeline would run once per registration
        services.TryAddScoped<IMediator, Mediator>();
        services.TryAddScoped<IEventPublisher, EventPublisher>();
        if (!services.Any(d => d.ServiceType == typeof(IPipelineBehavior<>) && d.ImplementationType == typeof(ValidationPipelineBehavior<>)))
            services.AddScoped(typeof(IPipelineBehavior<>), typeof(ValidationPipelineBehavior<>));
        if (!services.Any(d => d.ServiceType == typeof(IPipelineBehavior<,>) && d.ImplementationType == typeof(ValidationPipelineBehavior<,>)))
            services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationPipelineBehavior<,>));
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        // Commands and queries
        services.AddScoped<ICommandHandler<RebuildProjectionsCommand>, RebuildProjectionsCommandHandler>();
        services.AddScoped<IQueryHandler<GetWeightEvolutionQuery, WeightEvolutionResponse>, GetWeightEvolutionQueryHandler>();
        services.AddScoped<IQueryHandler<GetPerimetersEvolutionQuery, List<PerimetersPoint>>, GetPerimetersEvolutionQueryHandler>();
        services.AddScoped<IQueryHandler<GetSkinFoldsEvolutionQuery, List<SkinFoldsPoint>>, GetSkinFoldsEvolutionQueryHandler>();
        services.AddScoped<IQueryHandler<GetBodyFatEvolutionQuery, List<BodyFatPoint>>, GetBodyFatEvolutionQueryHandler>();

        // Projectors: integration events of bodymetrics -> projections
        services.AddScoped<IIntegrationEventHandler<WeightRecordedIntegrationEvent>, WeightProjector>();
        services.AddScoped<IIntegrationEventHandler<WeightDeletedIntegrationEvent>, WeightProjector>();
        services.AddScoped<IIntegrationEventHandler<PerimetersRecordedIntegrationEvent>, PerimetersProjector>();
        services.AddScoped<IIntegrationEventHandler<PerimetersDeletedIntegrationEvent>, PerimetersProjector>();
        services.AddScoped<IIntegrationEventHandler<SkinFoldsRecordedIntegrationEvent>, SkinFoldsProjector>();
        services.AddScoped<IIntegrationEventHandler<SkinFoldsDeletedIntegrationEvent>, SkinFoldsProjector>();
        services.AddScoped<IIntegrationEventHandler<BodyFatRecordedIntegrationEvent>, BodyFatProjector>();
        services.AddScoped<IIntegrationEventHandler<BodyFatDeletedIntegrationEvent>, BodyFatProjector>();

        // UserProfile: the sex, for the fat percentage of the skinfolds
        services.AddScoped<IIntegrationEventHandler<ProfileRecordedIntegrationEvent>, UserProfileProjector>();

        // Training: projectors of finished sessions / location renames and the queries of the charts
        services.AddScoped<IIntegrationEventHandler<TrainingSessionFinishedIntegrationEvent>, TrainingSessionProjector>();
        services.AddScoped<IIntegrationEventHandler<TrainingLocationRenamedIntegrationEvent>, TrainingLocationProjector>();
        services.AddScoped<IQueryHandler<GetTrainingVolumeQuery, List<WeeklyVolumePoint>>, GetTrainingVolumeQueryHandler>();
        services.AddScoped<IQueryHandler<GetTrainingSessionsQuery, List<TrainingSessionSummaryResponse>>, GetTrainingSessionsQueryHandler>();
        services.AddScoped<IQueryHandler<GetExercisesProgressQuery, List<ExerciseProgressSummary>>, GetExercisesProgressQueryHandler>();
        services.AddScoped<IQueryHandler<GetExerciseProgressQuery, ExerciseProgressResponse?>, GetExerciseProgressQueryHandler>();
        services.AddScoped<IQueryHandler<GetDashboardTrainingLocationsQuery, DashboardTrainingLocationsResponse>, GetDashboardTrainingLocationsQueryHandler>();

        // Nutrition: the daily totals of the FatSecret diary, read next to the sessions and the weight
        services.AddScoped<IIntegrationEventHandler<DiaryDayRecordedIntegrationEvent>, NutritionDayProjector>();
        services.AddScoped<IIntegrationEventHandler<DiaryDayDeletedIntegrationEvent>, NutritionDayProjector>();
        services.AddScoped<IQueryHandler<GetNutritionEvolutionQuery, NutritionEvolutionResponse>, GetNutritionEvolutionQueryHandler>();

        // Neat: the activities outside training
        services.AddScoped<IIntegrationEventHandler<ActivityRecordedIntegrationEvent>, ActivityProjector>();
        services.AddScoped<IIntegrationEventHandler<ActivityDeletedIntegrationEvent>, ActivityProjector>();
        services.AddScoped<IQueryHandler<GetActivityEvolutionQuery, List<ActivityWeek>>, GetActivityEvolutionQueryHandler>();

        // MCP: bounded read queries for AI clients
        services.AddScoped<IQueryHandler<GetMcpOverviewQuery, McpOverviewResponse>, GetMcpOverviewQueryHandler>();
        services.AddScoped<IQueryHandler<GetMcpBodyCompositionQuery, McpBodyCompositionResponse>, GetMcpBodyCompositionQueryHandler>();
        services.AddScoped<IQueryHandler<GetMcpTrainingLoadQuery, McpTrainingLoadResponse>, GetMcpTrainingLoadQueryHandler>();
        services.AddScoped<IQueryHandler<GetMcpStrengthProgressQuery, McpStrengthProgressResponse>, GetMcpStrengthProgressQueryHandler>();
        services.AddScoped<IQueryHandler<GetMcpExerciseDetailQuery, McpExerciseDetailResponse?>, GetMcpExerciseDetailQueryHandler>();
        services.AddScoped<IQueryHandler<GetMcpNutritionHistoryQuery, McpNutritionHistoryResponse>, GetMcpNutritionHistoryQueryHandler>();
        return services;
    }
}
