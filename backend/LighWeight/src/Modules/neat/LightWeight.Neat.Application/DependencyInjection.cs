using FluentValidation;
using LightWeight.Neat.Application.Commands.Activities.CorrectActivity;
using LightWeight.Neat.Application.Commands.Activities.DeleteActivity;
using LightWeight.Neat.Application.Commands.Activities.LogActivity;
using LightWeight.Neat.Application.Commands.Activities.UndoActivity;
using LightWeight.Neat.Application.Commands.Templates.CreateActivityTemplate;
using LightWeight.Neat.Application.Commands.Templates.DeleteActivityTemplate;
using LightWeight.Neat.Application.Commands.Templates.UpdateActivityTemplate;
using LightWeight.Neat.Application.Events;
using LightWeight.Neat.Application.Queries.GetActivityHistory;
using LightWeight.Neat.Application.Queries.GetActivityTemplates;
using LightWeight.Neat.Domain.Events;
using LightWeight.shared.Behavior;
using LightWeight.shared.Contracts.Dashboard;
using LightWeight.shared.Mediator;
using LightWeight.shared.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LightWeight.Neat.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddNeatApplication(this IServiceCollection services)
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
        services.AddScoped<ICommandHandler<CreateActivityTemplateCommand, Guid>, CreateActivityTemplateCommandHandler>();
        services.AddScoped<ICommandHandler<UpdateActivityTemplateCommand>, UpdateActivityTemplateCommandHandler>();
        services.AddScoped<ICommandHandler<DeleteActivityTemplateCommand>, DeleteActivityTemplateCommandHandler>();
        services.AddScoped<ICommandHandler<LogActivityCommand, int>, LogActivityCommandHandler>();
        services.AddScoped<ICommandHandler<UndoActivityCommand, int>, UndoActivityCommandHandler>();
        services.AddScoped<ICommandHandler<CorrectActivityCommand>, CorrectActivityCommandHandler>();
        services.AddScoped<ICommandHandler<DeleteActivityCommand>, DeleteActivityCommandHandler>();
        services.AddScoped<IQueryHandler<GetActivityTemplatesQuery, List<ActivityTemplateResponse>>, GetActivityTemplatesQueryHandler>();
        services.AddScoped<IQueryHandler<GetActivityHistoryQuery, List<ActivityResponse>>, GetActivityHistoryQueryHandler>();

        // The dashboard asks to publish again the activities of a user when it rebuilds its projections
        services.AddScoped<IIntegrationEventHandler<RebuildRequestedIntegrationEvent>, RebuildRequestedIntegrationEventHandler>();

        // Domain events -> integration events. They are dispatched by the module's UnitOfWork after saving
        services.AddScoped<IDomainEventHandler<ActivityRecordedDomainEvent>, ActivityDomainEventsHandler>();
        services.AddScoped<IDomainEventHandler<ActivityDeletedDomainEvent>, ActivityDomainEventsHandler>();
        return services;
    }
}
