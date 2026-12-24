using FluentMigrator.Runner;
using FluentMigrator.Runner.Processors;
using LightWeight.Neat.Application;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.Neat.Domain.Uow;
using LightWeight.Neat.Infrastructure.Persistence;
using LightWeight.Neat.Infrastructure.Persistence.Repositories;
using LightWeight.shared.Messaging;
using LightWeight.shared.Migrations;
using LightWeight.shared.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace LightWeight.Neat.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNeatInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<NeatDbContext>(options =>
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
                "Neat"
            ));

        services.AddScoped<INeatUnitOfWork, NeatUnitOfWork>();
        services.AddScoped<IActivityTemplateRepository, ActivityTemplateRepository>();
        services.AddScoped<IActivityLogRepository, ActivityLogRepository>();
        services.TryAddScoped<IEventDispatcher, EventDispatcher>();
        services.TryAddSingleton<IClock, SystemClock>();

        return services;
    }

    public static IServiceCollection AddNeatModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddNeatApplication();
        services.AddNeatInfrastructure(configuration);
        return services;
    }
}
