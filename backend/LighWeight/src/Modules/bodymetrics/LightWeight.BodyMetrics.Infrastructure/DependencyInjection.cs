using FluentMigrator.Runner;
using FluentMigrator.Runner.Processors;
using LightWeight.BodyMetrics.Application;
using LightWeight.BodyMetrics.Application.AI;
using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.BodyMetrics.Infrastructure.AI;
using LightWeight.BodyMetrics.Infrastructure.Background;
using LightWeight.BodyMetrics.Infrastructure.Persistence;
using LightWeight.BodyMetrics.Infrastructure.Persistence.Repositories;
using LightWeight.BodyMetrics.Infrastructure.Storage;
using LightWeight.shared.Messaging;
using LightWeight.shared.Migrations;
using LightWeight.shared.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace LightWeight.BodyMetrics.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBodyMetricsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<BodyMetricsDbContext>(options =>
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
                "BodyMetrics"
            ));

        services.AddScoped<IBodyMetricsUnitOfWork, BodyMetricsUnitOfWork>();
        services.AddScoped<IWeightMeasurementRepository, WeightMeasurementRepository>();
        services.AddScoped<IPerimetersRepository, PerimetersRepository>();
        services.AddScoped<ISkinFoldsRepository, SkinFoldsRepository>();
        services.AddScoped<IBodyFatMeasurementRepository, BodyFatMeasurementRepository>();
        services.AddScoped<IBodyFatEstimationUsageStore, BodyFatEstimationUsageStore>();
        services.AddScoped<IPhotoVaultRepository, PhotoVaultRepository>();
        services.AddScoped<IProgressPhotoRepository, ProgressPhotoRepository>();

        var bodyFatAiOptions = new BodyFatAiOptions();
        configuration.GetSection(BodyFatAiOptions.SectionName).Bind(bodyFatAiOptions);
        services.AddSingleton(bodyFatAiOptions);
        // Without default HTTP loggers so API keys and transient photo payloads are never written to logs
        services.AddHttpClient<IBodyFatVisionEstimator, AnthropicBodyFatVisionEstimator>(client =>
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(bodyFatAiOptions.TimeoutSeconds, 10, 180)))
            .RemoveAllLoggers();

        string photoRootPath = configuration[$"{PhotoStorageOptions.SectionName}:RootPath"]
            ?? Path.Combine(AppContext.BaseDirectory, "data", "photos");
        services.AddSingleton(new PhotoStorageOptions { RootPath = photoRootPath });
        services.AddSingleton<IPhotoStorage, LocalDiskPhotoStorage>();
        services.AddHostedService<OrphanPhotoCleanupBackground>();

        services.TryAddScoped<IEventDispatcher, EventDispatcher>();
        services.TryAddSingleton<IClock, SystemClock>();

        return services;
    }

    public static IServiceCollection AddBodyMetricsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddBodyMetricsApplication();
        services.AddBodyMetricsInfrastructure(configuration);
        return services;
    }
}
