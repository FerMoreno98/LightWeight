using FluentMigrator.Runner;
using FluentMigrator.Runner.Processors;
using LightWeight.shared.Messaging;
using LightWeight.shared.Migrations;
using LightWeight.shared.Types;
using LightWeight.Training.Application;
using LightWeight.Training.Application.Projections.UserNames;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;
using LightWeight.Training.Infrastructure.Persistence;
using LightWeight.Training.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LightWeight.Training.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTrainingInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<TrainingDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        services.AddFluentMigratorCore()
            .ConfigureRunner(rb => rb
                .AddPostgres()
                .WithGlobalConnectionString(configuration.GetConnectionString("DefaultConnection"))
                .ScanIn(typeof(DependencyInjection).Assembly).For.Migrations()
            )
            .AddLogging(lb => lb.AddFluentMigratorConsole())
            .Configure<SelectingProcessorAccessorOptions>(options =>
            {
                options.ProcessorId = "PostgreSQL";
            });

        services.AddScoped<IModuleMigrationManager>(sp =>
            new ModuleMigrationManager(
                sp.GetRequiredService<IMigrationRunner>(),
                sp.GetRequiredService<ILogger<ModuleMigrationManager>>(),
                "Training"
            ));

        services.AddScoped<ITrainingUnitOfWork, TrainingUnitOfWork>();
        services.AddScoped<IMacrocycleRepository,MacrocycleRepository>();
        services.AddScoped<IProgramRepository,ProgramRepository>();
        services.AddScoped<IExerciseRepository,ExerciseRepository>();
        services.AddScoped<ITrainingLocationRepository,TrainingLocationRepository>();
        services.AddScoped<ITrainingSessionRepository,TrainingSessionRepository>();
        services.AddScoped<IUserNameProjectionStore,UserNameProjectionStore>();
        services.AddScoped<IEventDispatcher, EventDispatcher>();
        services.AddSingleton<IClock, SystemClock>();

        return services;
    }

    public static IServiceCollection AddTrainingModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddTrainingApplication();
        services.AddTrainingInfrastructure(configuration);
        return services;
    }
}
