using LightWeight.BodyMetrics.Application.Services;
using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.BodyMetrics.Application.Utils;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.shared.Types;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace LightWeight.BodyMetrics.UnitTests.Application;

public class OrphanPhotoCleanupTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 3, 0, 0, DateTimeKind.Utc);

    private readonly IProgressPhotoRepository _photos = Substitute.For<IProgressPhotoRepository>();
    private readonly IPhotoStorage _storage = Substitute.For<IPhotoStorage>();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly ILogger<OrphanPhotoCleaner> _logger = Substitute.For<ILogger<OrphanPhotoCleaner>>();

    public OrphanPhotoCleanupTests()
    {
        _clock.UtcNow.Returns(Now);
    }

    // ---------------------------------------------------------------- PhotoCleanupSchedule

    [Fact]
    public void NextRunUtc_BeforeFourAmMadridInWinter_ReturnsSameDayAtThreeAmUtc()
    {
        // 2026-01-15 02:30 UTC == 03:30 Europe/Madrid (UTC+1) -> next run is 04:00 Madrid == 03:00 UTC
        DateTime now = new(2026, 1, 15, 2, 30, 0, DateTimeKind.Utc);

        DateTime next = PhotoCleanupSchedule.NextRunUtc(now);

        Assert.Equal(new DateTime(2026, 1, 15, 3, 0, 0, DateTimeKind.Utc), next);
    }

    [Fact]
    public void NextRunUtc_AtOrAfterFourAmMadridInSummer_ReturnsNextDayAtTwoAmUtc()
    {
        // 2026-07-15 02:00 UTC == 04:00 Europe/Madrid (UTC+2) -> already at run time, so next day 04:00 Madrid == 02:00 UTC
        DateTime now = new(2026, 7, 15, 2, 0, 0, DateTimeKind.Utc);

        DateTime next = PhotoCleanupSchedule.NextRunUtc(now);

        Assert.Equal(new DateTime(2026, 7, 16, 2, 0, 0, DateTimeKind.Utc), next);
    }

    [Fact]
    public void NextRunUtc_AcrossSpringDstChange_StillTargetsFourAmMadrid()
    {
        // Spain switches to CEST (UTC+2) on Sunday 2026-03-29 at 02:00 -> 03:00
        // At 2026-03-28 12:00 UTC (13:00 CET), next run is 2026-03-29 04:00 CEST == 2026-03-29 02:00 UTC
        DateTime now = new(2026, 3, 28, 12, 0, 0, DateTimeKind.Utc);

        DateTime next = PhotoCleanupSchedule.NextRunUtc(now);

        Assert.Equal(new DateTime(2026, 3, 29, 2, 0, 0, DateTimeKind.Utc), next);
    }

    [Fact]
    public void NextRunUtc_AcrossAutumnDstChange_StillTargetsFourAmMadrid()
    {
        // Spain switches back to CET (UTC+1) on Sunday 2026-10-25 at 03:00 -> 02:00
        // At 2026-10-24 12:00 UTC (14:00 CEST), next run is 2026-10-25 04:00 CET == 2026-10-25 03:00 UTC
        DateTime now = new(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc);

        DateTime next = PhotoCleanupSchedule.NextRunUtc(now);

        Assert.Equal(new DateTime(2026, 10, 25, 3, 0, 0, DateTimeKind.Utc), next);
    }

    // ---------------------------------------------------------------- OrphanPhotoCleaner

    [Fact]
    public async Task CleanAsync_WhenNoOldFilesExist_SkipsRepositoryLookupAndReturnsPurgedTempCount()
    {
        DateTime expectedCutoff = Now - OrphanPhotoCleaner.MinOrphanAge;
        _storage.PurgeStaleTempFilesAsync(expectedCutoff, Arg.Any<CancellationToken>()).Returns(3);
        _storage.ListOlderThanAsync(expectedCutoff, Arg.Any<CancellationToken>()).Returns([]);

        var cleaner = new OrphanPhotoCleaner(_photos, _storage, _clock, _logger);

        OrphanPhotoCleanupResult result = await cleaner.CleanAsync();

        Assert.Equal(new OrphanPhotoCleanupResult(DeletedPhotos: 0, PurgedTempFiles: 3, FailedDeletions: 0), result);
        await _photos.DidNotReceive().GetExistingStorageKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
        await _storage.DidNotReceive().DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CleanAsync_DeletesOnlyOrphansAndLeavesPersistedPhotosUntouched()
    {
        DateTime expectedCutoff = Now - OrphanPhotoCleaner.MinOrphanAge;
        string kept1 = $"{Guid.CreateVersion7():D}/{Guid.CreateVersion7():D}";
        string orphan1 = $"{Guid.CreateVersion7():D}/{Guid.CreateVersion7():D}";
        string kept2 = $"{Guid.CreateVersion7():D}/{Guid.CreateVersion7():D}";
        string orphan2 = $"{Guid.CreateVersion7():D}/{Guid.CreateVersion7():D}";

        _storage.PurgeStaleTempFilesAsync(expectedCutoff, Arg.Any<CancellationToken>()).Returns(1);
        _storage.ListOlderThanAsync(expectedCutoff, Arg.Any<CancellationToken>())
            .Returns([kept1, orphan1, kept2, orphan2]);
        _photos.GetExistingStorageKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.Ordinal) { kept1, kept2 });

        var cleaner = new OrphanPhotoCleaner(_photos, _storage, _clock, _logger);

        OrphanPhotoCleanupResult result = await cleaner.CleanAsync();

        Assert.Equal(new OrphanPhotoCleanupResult(DeletedPhotos: 2, PurgedTempFiles: 1, FailedDeletions: 0), result);
        await _storage.Received(1).DeleteAsync(orphan1, Arg.Any<CancellationToken>());
        await _storage.Received(1).DeleteAsync(orphan2, Arg.Any<CancellationToken>());
        await _storage.DidNotReceive().DeleteAsync(kept1, Arg.Any<CancellationToken>());
        await _storage.DidNotReceive().DeleteAsync(kept2, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CleanAsync_QueriesRepositoryInBatchesWhenCandidatesExceedBatchSize()
    {
        int totalCandidates = OrphanPhotoCleaner.LookupBatchSize + 35;
        List<string> candidates = Enumerable.Range(0, totalCandidates)
            .Select(_ => $"{Guid.CreateVersion7():D}/{Guid.CreateVersion7():D}")
            .ToList();

        // Mark every candidate except 2 (one in batch 1, one in batch 2) as persisted
        string orphanInBatch1 = candidates[0];
        string orphanInBatch2 = candidates[OrphanPhotoCleaner.LookupBatchSize + 10];
        HashSet<string> persisted = candidates.Where(k => k != orphanInBatch1 && k != orphanInBatch2).ToHashSet(StringComparer.Ordinal);

        _storage.ListOlderThanAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(candidates);
        _photos.GetExistingStorageKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                IReadOnlyCollection<string> batch = callInfo.Arg<IReadOnlyCollection<string>>();
                return batch.Where(persisted.Contains).ToHashSet(StringComparer.Ordinal);
            });

        var cleaner = new OrphanPhotoCleaner(_photos, _storage, _clock, _logger);

        OrphanPhotoCleanupResult result = await cleaner.CleanAsync();

        Assert.Equal(2, result.DeletedPhotos);
        Assert.Equal(0, result.FailedDeletions);
        await _photos.Received(2).GetExistingStorageKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
        await _storage.Received(1).DeleteAsync(orphanInBatch1, Arg.Any<CancellationToken>());
        await _storage.Received(1).DeleteAsync(orphanInBatch2, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CleanAsync_WhenOneDeletionFails_LogsFailureAndContinuesDeletingOthers()
    {
        string failingOrphan = $"{Guid.CreateVersion7():D}/{Guid.CreateVersion7():D}";
        string healthyOrphan = $"{Guid.CreateVersion7():D}/{Guid.CreateVersion7():D}";

        _storage.ListOlderThanAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([failingOrphan, healthyOrphan]);
        _photos.GetExistingStorageKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _storage.DeleteAsync(failingOrphan, Arg.Any<CancellationToken>())
            .ThrowsAsync(new IOException("File locked"));

        var cleaner = new OrphanPhotoCleaner(_photos, _storage, _clock, _logger);

        OrphanPhotoCleanupResult result = await cleaner.CleanAsync();

        Assert.Equal(new OrphanPhotoCleanupResult(DeletedPhotos: 1, PurgedTempFiles: 0, FailedDeletions: 1), result);
        await _storage.Received(1).DeleteAsync(healthyOrphan, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CleanAsync_WhenCancelledDuringDeletion_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        string orphan = $"{Guid.CreateVersion7():D}/{Guid.CreateVersion7():D}";

        _storage.ListOlderThanAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([orphan]);
        _photos.GetExistingStorageKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _storage.DeleteAsync(orphan, Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var cleaner = new OrphanPhotoCleaner(_photos, _storage, _clock, _logger);

        await Assert.ThrowsAsync<OperationCanceledException>(() => cleaner.CleanAsync(cts.Token));
    }
}
