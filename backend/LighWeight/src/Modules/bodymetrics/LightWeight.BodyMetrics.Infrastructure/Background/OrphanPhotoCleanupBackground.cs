using LightWeight.BodyMetrics.Application.Services;
using LightWeight.BodyMetrics.Application.Utils;
using LightWeight.shared.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LightWeight.BodyMetrics.Infrastructure.Background;

/// <summary>
/// Every night at 04:00 (Europe/Madrid) reconciles encrypted photo files on disk against the database
/// and deletes orphans older than the safety grace window.
/// </summary>
internal sealed class OrphanPhotoCleanupBackground(
    IServiceScopeFactory scopeFactory,
    IClock clock,
    ILogger<OrphanPhotoCleanupBackground> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            DateTime next = PhotoCleanupSchedule.NextRunUtc(clock.UtcNow);
            TimeSpan wait = next - clock.UtcNow;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, stoppingToken);

            try
            {
                await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                OrphanPhotoCleanupResult result = await scope.ServiceProvider
                    .GetRequiredService<OrphanPhotoCleaner>()
                    .CleanAsync(stoppingToken);

                logger.LogInformation(
                    "Nightly orphan photo sweep finished: {DeletedPhotos} orphan photos deleted, {PurgedTempFiles} stale temp files purged, {FailedDeletions} failures",
                    result.DeletedPhotos,
                    result.PurgedTempFiles,
                    result.FailedDeletions);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Nightly orphan photo sweep failed");
            }
        }
    }
}
