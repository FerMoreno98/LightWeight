using FluentValidation;
using LightWeight.BodyMetrics.Application.Events;
using LightWeight.BodyMetrics.Application.Commands.Weights.RegisterWeight;
using LightWeight.BodyMetrics.Application.Commands.Weights.CorrectWeight;
using LightWeight.BodyMetrics.Application.Commands.Weights.DeleteWeight;
using LightWeight.BodyMetrics.Application.Queries.Weights.GetWeightHistory;
using LightWeight.BodyMetrics.Application.Commands.Perimeters.RegisterPerimeters;
using LightWeight.BodyMetrics.Application.Commands.Perimeters.CorrectPerimeters;
using LightWeight.BodyMetrics.Application.Commands.Perimeters.DeletePerimeters;
using LightWeight.BodyMetrics.Application.Queries.Perimeters.GetPerimetersHistory;
using LightWeight.BodyMetrics.Application.Commands.SkinFolds.RegisterSkinFolds;
using LightWeight.BodyMetrics.Application.Commands.SkinFolds.CorrectSkinFolds;
using LightWeight.BodyMetrics.Application.Commands.SkinFolds.DeleteSkinFolds;
using LightWeight.BodyMetrics.Application.Queries.SkinFolds.GetSkinFoldsHistory;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.RegisterBodyFat;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.CorrectBodyFat;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.DeleteBodyFat;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.EstimateBodyFatFromPhotos;
using LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatHistory;
using LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatEstimationQuota;
using LightWeight.BodyMetrics.Application.Commands.Photos.CreatePhotoVault;
using LightWeight.BodyMetrics.Application.Commands.Photos.ChangePhotoVaultPassword;
using LightWeight.BodyMetrics.Application.Commands.Photos.ResetPhotoVault;
using LightWeight.BodyMetrics.Application.Commands.Photos.UploadProgressPhoto;
using LightWeight.BodyMetrics.Application.Commands.Photos.CorrectProgressPhoto;
using LightWeight.BodyMetrics.Application.Commands.Photos.DeleteProgressPhoto;
using LightWeight.BodyMetrics.Application.Queries.Photos;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetPhotoVault;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoHistory;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoCheckIns;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoFile;
using LightWeight.BodyMetrics.Application.Services;
using LightWeight.BodyMetrics.Domain.Events;
using LightWeight.shared.Behavior;
using LightWeight.shared.Contracts.Dashboard;
using LightWeight.shared.Mediator;
using LightWeight.shared.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LightWeight.BodyMetrics.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddBodyMetricsApplication(this IServiceCollection services)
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
        services.AddScoped<ICommandHandler<RegisterWeightCommand, Guid>, RegisterWeightCommandHandler>();
        services.AddScoped<ICommandHandler<CorrectWeightCommand>, CorrectWeightCommandHandler>();
        services.AddScoped<ICommandHandler<DeleteWeightCommand>, DeleteWeightCommandHandler>();
        services.AddScoped<IQueryHandler<GetWeightHistoryQuery, List<WeightResponse>>, GetWeightHistoryQueryHandler>();
        services.AddScoped<ICommandHandler<RegisterPerimetersCommand, Guid>, RegisterPerimetersCommandHandler>();
        services.AddScoped<ICommandHandler<CorrectPerimetersCommand>, CorrectPerimetersCommandHandler>();
        services.AddScoped<ICommandHandler<DeletePerimetersCommand>, DeletePerimetersCommandHandler>();
        services.AddScoped<IQueryHandler<GetPerimetersHistoryQuery, List<PerimetersResponse>>, GetPerimetersHistoryQueryHandler>();
        services.AddScoped<ICommandHandler<RegisterSkinFoldsCommand, Guid>, RegisterSkinFoldsCommandHandler>();
        services.AddScoped<ICommandHandler<CorrectSkinFoldsCommand>, CorrectSkinFoldsCommandHandler>();
        services.AddScoped<ICommandHandler<DeleteSkinFoldsCommand>, DeleteSkinFoldsCommandHandler>();
        services.AddScoped<IQueryHandler<GetSkinFoldsHistoryQuery, List<SkinFoldsResponse>>, GetSkinFoldsHistoryQueryHandler>();
        services.AddScoped<ICommandHandler<RegisterBodyFatCommand, Guid>, RegisterBodyFatCommandHandler>();
        services.AddScoped<ICommandHandler<CorrectBodyFatCommand>, CorrectBodyFatCommandHandler>();
        services.AddScoped<ICommandHandler<DeleteBodyFatCommand>, DeleteBodyFatCommandHandler>();
        services.AddScoped<IQueryHandler<GetBodyFatHistoryQuery, List<BodyFatResponse>>, GetBodyFatHistoryQueryHandler>();
        services.AddScoped<IQueryHandler<GetBodyFatEstimationQuotaQuery, BodyFatEstimationQuotaResponse>, GetBodyFatEstimationQuotaQueryHandler>();
        services.AddScoped<ICommandHandler<EstimateBodyFatFromPhotosCommand, EstimateBodyFatFromPhotosResponse>, EstimateBodyFatFromPhotosCommandHandler>();
        services.AddScoped<ICommandHandler<CreatePhotoVaultCommand, Guid>, CreatePhotoVaultCommandHandler>();
        services.AddScoped<ICommandHandler<ChangePhotoVaultPasswordCommand>, ChangePhotoVaultPasswordCommandHandler>();
        services.AddScoped<ICommandHandler<ResetPhotoVaultCommand>, ResetPhotoVaultCommandHandler>();
        services.AddScoped<ICommandHandler<UploadProgressPhotoCommand, Guid>, UploadProgressPhotoCommandHandler>();
        services.AddScoped<ICommandHandler<CorrectProgressPhotoCommand>, CorrectProgressPhotoCommandHandler>();
        services.AddScoped<ICommandHandler<DeleteProgressPhotoCommand>, DeleteProgressPhotoCommandHandler>();
        services.AddScoped<IQueryHandler<GetPhotoVaultQuery, PhotoVaultResponse?>, GetPhotoVaultQueryHandler>();
        services.AddScoped<IQueryHandler<GetProgressPhotoHistoryQuery, ProgressPhotoHistoryResponse>, GetProgressPhotoHistoryQueryHandler>();
        services.AddScoped<IQueryHandler<GetProgressPhotoCheckInsQuery, List<PhotoCheckInResponse>>, GetProgressPhotoCheckInsQueryHandler>();
        services.AddScoped<IQueryHandler<GetProgressPhotoFileQuery, ProgressPhotoFileResponse>, GetProgressPhotoFileQueryHandler>();
        services.AddScoped<OrphanPhotoCleaner>();

        // The dashboard asks to publish again the measurements of a user when it rebuilds its projections
        services.AddScoped<IIntegrationEventHandler<RebuildRequestedIntegrationEvent>, RebuildRequestedIntegrationEventHandler>();

        // Domain events -> integration events. They are dispatched by the module's UnitOfWork after saving
        services.AddScoped<IDomainEventHandler<WeightRegisteredDomainEvent>, WeightDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<WeightCorrectedDomainEvent>, WeightDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<WeightDeletedDomainEvent>, WeightDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<PerimetersRegisteredDomainEvent>, PerimetersDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<PerimetersCorrectedDomainEvent>, PerimetersDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<PerimetersDeletedDomainEvent>, PerimetersDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<SkinFoldsRegisteredDomainEvent>, SkinFoldsDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<SkinFoldsCorrectedDomainEvent>, SkinFoldsDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<SkinFoldsDeletedDomainEvent>, SkinFoldsDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<BodyFatRegisteredDomainEvent>, BodyFatDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<BodyFatCorrectedDomainEvent>, BodyFatDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<BodyFatDeletedDomainEvent>, BodyFatDomainEventsHandler>();
        return services;
    }
}
