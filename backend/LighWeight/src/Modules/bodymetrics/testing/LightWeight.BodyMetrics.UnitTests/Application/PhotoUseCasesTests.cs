using LightWeight.BodyMetrics.Application.Commands.Photos.ChangePhotoVaultPassword;
using LightWeight.BodyMetrics.Application.Commands.Photos.CorrectProgressPhoto;
using LightWeight.BodyMetrics.Application.Commands.Photos.CreatePhotoVault;
using LightWeight.BodyMetrics.Application.Commands.Photos.DeleteProgressPhoto;
using LightWeight.BodyMetrics.Application.Commands.Photos.ResetPhotoVault;
using LightWeight.BodyMetrics.Application.Commands.Photos.UploadProgressPhoto;
using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Queries.Photos;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetPhotoVault;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoCheckIns;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoFile;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoHistory;
using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.shared.Types;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace LightWeight.BodyMetrics.UnitTests.Application;

public class PhotoUseCasesTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 10, 0, 0, DateTimeKind.Utc);

    private readonly IPhotoVaultRepository _vaults = Substitute.For<IPhotoVaultRepository>();
    private readonly IProgressPhotoRepository _photos = Substitute.For<IProgressPhotoRepository>();
    private readonly IWeightMeasurementRepository _weights = Substitute.For<IWeightMeasurementRepository>();
    private readonly IPhotoStorage _storage = Substitute.For<IPhotoStorage>();
    private readonly IBodyMetricsUnitOfWork _uow = Substitute.For<IBodyMetricsUnitOfWork>();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly Guid _userId = Guid.CreateVersion7();

    public PhotoUseCasesTests()
    {
        _clock.UtcNow.Returns(Now);
    }

    private static byte[] ValidSalt() => Enumerable.Range(1, PhotoVault.SaltLengthBytes).Select(i => (byte)i).ToArray();
    private static byte[] ValidWrappedKey() => Enumerable.Repeat((byte)0xCD, 60).ToArray();
    private static MemoryStream Blob(int size = 128) => new(new byte[size]);

    // ---------------------------------------------------------------- PhotoVault Commands & Queries

    [Fact]
    public async Task CreatePhotoVault_WhenNoneExists_CreatesAndSaves()
    {
        _vaults.ExistsForUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(false);
        var handler = new CreatePhotoVaultCommandHandler(_vaults, _uow, _clock);

        Guid id = await handler.HandleAsync(new CreatePhotoVaultCommand(_userId, ValidSalt(), 600_000, ValidWrappedKey()));

        await _vaults.Received(1).AddAsync(
            Arg.Is<PhotoVault>(v => v.Id == id && v.UserId == _userId && v.Iterations == 600_000),
            Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreatePhotoVault_WhenAlreadyExists_ThrowsConflictAndDoesNotSave()
    {
        _vaults.ExistsForUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(true);
        var handler = new CreatePhotoVaultCommandHandler(_vaults, _uow, _clock);

        await Assert.ThrowsAsync<PhotoVaultAlreadyExistsApplicationException>(() =>
            handler.HandleAsync(new CreatePhotoVaultCommand(_userId, ValidSalt(), 600_000, ValidWrappedKey())));

        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChangePhotoVaultPassword_UpdatesExistingVault()
    {
        PhotoVault vault = PhotoVault.Create(_userId, ValidSalt(), 600_000, ValidWrappedKey(), Now.AddDays(-10));
        _vaults.GetByUserIdAsync(_userId, Arg.Any<CancellationToken>()).Returns(vault);
        var handler = new ChangePhotoVaultPasswordCommandHandler(_vaults, _uow, _clock);
        byte[] newSalt = Enumerable.Repeat((byte)0x77, PhotoVault.SaltLengthBytes).ToArray();
        byte[] newKey = Enumerable.Repeat((byte)0x88, 64).ToArray();

        await handler.HandleAsync(new ChangePhotoVaultPasswordCommand(_userId, newSalt, 650_000, newKey));

        Assert.Equal(newSalt, vault.Salt);
        Assert.Equal(650_000, vault.Iterations);
        Assert.Equal(newKey, vault.WrappedKey);
        Assert.Equal(Now, vault.UpdatedAt);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChangePhotoVaultPassword_WhenMissing_ThrowsNotFound()
    {
        _vaults.GetByUserIdAsync(_userId, Arg.Any<CancellationToken>()).Returns((PhotoVault?)null);
        var handler = new ChangePhotoVaultPasswordCommandHandler(_vaults, _uow, _clock);

        await Assert.ThrowsAsync<PhotoVaultNotFoundApplicationException>(() =>
            handler.HandleAsync(new ChangePhotoVaultPasswordCommand(_userId, ValidSalt(), 600_000, ValidWrappedKey())));
    }

    [Fact]
    public async Task ResetPhotoVault_DeletesDatabaseRowsBeforeDiskFiles()
    {
        PhotoVault vault = PhotoVault.Create(_userId, ValidSalt(), 600_000, ValidWrappedKey(), Now);
        ProgressPhoto p1 = ProgressPhoto.Create(_userId, Now.AddDays(-1), PhotoPose.Front, 128, 256, Now);
        _vaults.GetByUserIdAsync(_userId, Arg.Any<CancellationToken>()).Returns(vault);
        _photos.GetAllOfUserAsync(_userId, Arg.Any<CancellationToken>()).Returns([p1]);

        var callOrder = new List<string>();
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ => { callOrder.Add("db"); return Task.CompletedTask; });
        _storage.DeleteAllOfUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(_ => { callOrder.Add("disk"); return Task.CompletedTask; });

        var handler = new ResetPhotoVaultCommandHandler(_vaults, _photos, _storage, _uow, Substitute.For<ILogger<ResetPhotoVaultCommandHandler>>());

        await handler.HandleAsync(new ResetPhotoVaultCommand(_userId));

        _photos.Received(1).RemoveRange(Arg.Is<IEnumerable<ProgressPhoto>>(list => list.Single().Id == p1.Id));
        _vaults.Received(1).Remove(vault);
        Assert.Equal(new[] { "db", "disk" }, callOrder);
    }

    [Fact]
    public async Task GetPhotoVault_ReturnsVaultMetadataOrNull()
    {
        PhotoVault vault = PhotoVault.Create(_userId, ValidSalt(), 600_000, ValidWrappedKey(), Now);
        _vaults.GetByUserIdAsync(_userId, Arg.Any<CancellationToken>()).Returns(vault);
        var handler = new GetPhotoVaultQueryHandler(_vaults);

        PhotoVaultResponse? found = await handler.HandleAsync(new GetPhotoVaultQuery(_userId));
        PhotoVaultResponse? missing = await handler.HandleAsync(new GetPhotoVaultQuery(Guid.CreateVersion7()));

        Assert.NotNull(found);
        Assert.Equal(600_000, found!.Iterations);
        Assert.Equal(vault.Salt, found.Salt);
        Assert.Null(missing);
    }

    // ---------------------------------------------------------------- ProgressPhoto Commands

    [Fact]
    public async Task UploadProgressPhoto_SavesFilesFirstThenPersistsRow()
    {
        _vaults.ExistsForUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(true);
        _photos.CountOfUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(5);

        var callOrder = new List<string>();
        _storage.SaveAsync(Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(_ => { callOrder.Add("disk"); return Task.CompletedTask; });
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => { callOrder.Add("db"); return Task.CompletedTask; });

        var handler = new UploadProgressPhotoCommandHandler(
            _vaults, _photos, _storage, _uow, _clock, Substitute.For<ILogger<UploadProgressPhotoCommandHandler>>());

        using var thumb = Blob(200);
        using var view = Blob(2000);
        Guid id = await handler.HandleAsync(
            new UploadProgressPhotoCommand(_userId, Now.AddDays(-1), PhotoPose.Front, thumb, 200, view, 2000));

        Assert.Equal(new[] { "disk", "db" }, callOrder);
        await _photos.Received(1).AddAsync(
            Arg.Is<ProgressPhoto>(p => p.Id == id && p.UserId == _userId && p.Pose == PhotoPose.Front && p.ThumbSize == 200 && p.ViewSize == 2000),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadProgressPhoto_WithoutVault_ThrowsNotFoundAndDoesNotTouchStorage()
    {
        _vaults.ExistsForUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(false);
        var handler = new UploadProgressPhotoCommandHandler(
            _vaults, _photos, _storage, _uow, _clock, Substitute.For<ILogger<UploadProgressPhotoCommandHandler>>());

        using var thumb = Blob();
        using var view = Blob();
        await Assert.ThrowsAsync<PhotoVaultNotFoundApplicationException>(() =>
            handler.HandleAsync(new UploadProgressPhotoCommand(_userId, Now, PhotoPose.Front, thumb, 128, view, 128)));

        await _storage.DidNotReceive().SaveAsync(Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadProgressPhoto_WhenQuotaReached_ThrowsConflictAndDoesNotTouchStorage()
    {
        _vaults.ExistsForUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(true);
        _photos.CountOfUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(ProgressPhoto.MaxPhotosPerUser);
        var handler = new UploadProgressPhotoCommandHandler(
            _vaults, _photos, _storage, _uow, _clock, Substitute.For<ILogger<UploadProgressPhotoCommandHandler>>());

        using var thumb = Blob();
        using var view = Blob();
        await Assert.ThrowsAsync<PhotoQuotaExceededApplicationException>(() =>
            handler.HandleAsync(new UploadProgressPhotoCommand(_userId, Now, PhotoPose.Side, thumb, 128, view, 128)));

        await _storage.DidNotReceive().SaveAsync(Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadProgressPhoto_WhenDatabaseFails_CompensatesByDeletingWrittenFiles()
    {
        _vaults.ExistsForUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(true);
        _photos.CountOfUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(0);
        string? savedKey = null;
        _storage.SaveAsync(Arg.Do<string>(k => savedKey = k), Arg.Any<Stream>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("DB down"));

        var handler = new UploadProgressPhotoCommandHandler(
            _vaults, _photos, _storage, _uow, _clock, Substitute.For<ILogger<UploadProgressPhotoCommandHandler>>());

        using var thumb = Blob();
        using var view = Blob();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new UploadProgressPhotoCommand(_userId, Now, PhotoPose.Back, thumb, 128, view, 128)));

        Assert.NotNull(savedKey);
        await _storage.Received(1).DeleteAsync(savedKey!, CancellationToken.None);
    }

    [Fact]
    public async Task CorrectProgressPhoto_OfAnotherUser_ThrowsUnauthorized()
    {
        ProgressPhoto photo = ProgressPhoto.Create(Guid.CreateVersion7(), Now.AddDays(-2), PhotoPose.Front, 128, 256, Now);
        _photos.GetByIdAsync(photo.Id, Arg.Any<CancellationToken>()).Returns(photo);
        var handler = new CorrectProgressPhotoCommandHandler(_photos, _uow, _clock);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.HandleAsync(new CorrectProgressPhotoCommand(photo.Id, _userId, Now.AddDays(-1), PhotoPose.Side)));

        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteProgressPhoto_DeletesDbRowFirstThenStorageFiles()
    {
        ProgressPhoto photo = ProgressPhoto.Create(_userId, Now.AddDays(-2), PhotoPose.Front, 128, 256, Now);
        _photos.GetByIdAsync(photo.Id, Arg.Any<CancellationToken>()).Returns(photo);

        var callOrder = new List<string>();
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ => { callOrder.Add("db"); return Task.CompletedTask; });
        _storage.DeleteAsync(photo.StorageKey, Arg.Any<CancellationToken>()).Returns(_ => { callOrder.Add("disk"); return Task.CompletedTask; });

        var handler = new DeleteProgressPhotoCommandHandler(
            _photos, _storage, _uow, Substitute.For<ILogger<DeleteProgressPhotoCommandHandler>>());

        await handler.HandleAsync(new DeleteProgressPhotoCommand(photo.Id, _userId));

        _photos.Received(1).Remove(photo);
        Assert.Equal(new[] { "db", "disk" }, callOrder);
    }

    [Fact]
    public async Task DeleteProgressPhoto_OfAnotherUser_ThrowsUnauthorizedAndDoesNotTouchStorage()
    {
        ProgressPhoto photo = ProgressPhoto.Create(Guid.CreateVersion7(), Now.AddDays(-2), PhotoPose.Front, 128, 256, Now);
        _photos.GetByIdAsync(photo.Id, Arg.Any<CancellationToken>()).Returns(photo);
        var handler = new DeleteProgressPhotoCommandHandler(
            _photos, _storage, _uow, Substitute.For<ILogger<DeleteProgressPhotoCommandHandler>>());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.HandleAsync(new DeleteProgressPhotoCommand(photo.Id, _userId)));

        _photos.DidNotReceive().Remove(Arg.Any<ProgressPhoto>());
        await _storage.DidNotReceive().DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    // ---------------------------------------------------------------- Queries & Nearest Weight (±7 days)

    [Fact]
    public async Task GetProgressPhotoHistory_GroupsByDateClampsPaginationAndMatchesNearestWeight()
    {
        var day1 = new DateTime(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc); // exact weight same day
        var day2 = new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc); // symmetric tie: -2d vs +2d → prefers -2d
        var day3 = new DateTime(2026, 10, 01, 8, 0, 0, DateTimeKind.Utc); // no weight within ±7d → null

        ProgressPhoto p1Back = ProgressPhoto.Create(_userId, day1, PhotoPose.Back, 128, 256, Now);
        ProgressPhoto p1Front = ProgressPhoto.Create(_userId, day1.AddHours(2), PhotoPose.Front, 128, 256, Now);
        ProgressPhoto p2Side = ProgressPhoto.Create(_userId, day2, PhotoPose.Side, 128, 256, Now);
        ProgressPhoto p3Front = ProgressPhoto.Create(_userId, day3, PhotoPose.Front, 128, 256, Now);

        _photos.GetPageByDatesAsync(_userId, 0, 10, Arg.Any<CancellationToken>())
            .Returns(([p1Front, p1Back, p2Side, p3Front], TotalDates: 15));

        WeightMeasurement wExactMorning = WeightMeasurement.Create(_userId, 79.4m, new DateTime(2026, 11, 20, 7, 0, 0, DateTimeKind.Utc), Now);
        WeightMeasurement wExactEvening = WeightMeasurement.Create(_userId, 79.1m, new DateTime(2026, 11, 20, 18, 0, 0, DateTimeKind.Utc), Now);
        WeightMeasurement wTieBefore = WeightMeasurement.Create(_userId, 80.5m, new DateTime(2026, 11, 08, 8, 0, 0, DateTimeKind.Utc), Now);
        WeightMeasurement wTieAfter = WeightMeasurement.Create(_userId, 80.2m, new DateTime(2026, 11, 12, 8, 0, 0, DateTimeKind.Utc), Now);
        WeightMeasurement wTooFar = WeightMeasurement.Create(_userId, 84.0m, new DateTime(2026, 09, 23, 8, 0, 0, DateTimeKind.Utc), Now); // 8 days before day3

        _weights.GetInDateRangeAsync(_userId, Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([wTooFar, wTieBefore, wTieAfter, wExactMorning, wExactEvening]);

        var handler = new GetProgressPhotoHistoryQueryHandler(_photos, _weights);

        // Pass negative skip to verify clamping inside query handler
        ProgressPhotoHistoryResponse response = await handler.HandleAsync(
            new GetProgressPhotoHistoryQuery(_userId, SkipSessions: -5, TakeSessions: 10));

        Assert.Equal(15, response.TotalSessions);
        Assert.True(response.HasMore);
        Assert.Equal(3, response.Sessions.Count);

        // Day 1: Front ordered before Back; exact day prefers latest reading (79.1 kg)
        PhotoCheckInResponse s1 = response.Sessions[0];
        Assert.Equal(new DateOnly(2026, 11, 20), s1.Date);
        Assert.Equal(new[] { PhotoPose.Front, PhotoPose.Back }, s1.Photos.Select(p => p.Pose));
        Assert.NotNull(s1.NearestWeight);
        Assert.Equal(79.1m, s1.NearestWeight!.Weight);
        Assert.True(s1.NearestWeight.IsExactDay);

        // Day 2: -2d vs +2d tie prefers earlier weight (80.5 kg) with IsExactDay = false
        PhotoCheckInResponse s2 = response.Sessions[1];
        Assert.Equal(new DateOnly(2026, 11, 10), s2.Date);
        Assert.NotNull(s2.NearestWeight);
        Assert.Equal(80.5m, s2.NearestWeight!.Weight);
        Assert.False(s2.NearestWeight.IsExactDay);

        // Day 3: 8 days away is outside ±7d window → null
        PhotoCheckInResponse s3 = response.Sessions[2];
        Assert.Equal(new DateOnly(2026, 10, 01), s3.Date);
        Assert.Null(s3.NearestWeight);

        // Verify weights were queried only for [2026-09-24 00:00Z, 2026-11-27 23:59:59.9999999Z]
        await _weights.Received(1).GetInDateRangeAsync(
            _userId,
            new DateTime(2026, 09, 24, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc).AddTicks(-1),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetProgressPhotoCheckIns_ReturnsAllDatesWithNearestWeightWithin7Days()
    {
        var day = new DateTime(2026, 11, 15, 9, 0, 0, DateTimeKind.Utc);
        ProgressPhoto photo = ProgressPhoto.Create(_userId, day, PhotoPose.Front, 128, 256, Now);
        WeightMeasurement wAtBoundary = WeightMeasurement.Create(_userId, 81.2m, new DateTime(2026, 11, 08, 9, 0, 0, DateTimeKind.Utc), Now); // exactly -7 days

        _photos.GetAllOfUserAsync(_userId, Arg.Any<CancellationToken>()).Returns([photo]);
        _weights.GetInDateRangeAsync(_userId, Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([wAtBoundary]);

        var handler = new GetProgressPhotoCheckInsQueryHandler(_photos, _weights);

        List<PhotoCheckInResponse> result = await handler.HandleAsync(new GetProgressPhotoCheckInsQuery(_userId));

        PhotoCheckInResponse checkIn = Assert.Single(result);
        Assert.Equal(new DateOnly(2026, 11, 15), checkIn.Date);
        Assert.NotNull(checkIn.NearestWeight);
        Assert.Equal(81.2m, checkIn.NearestWeight!.Weight);
        Assert.False(checkIn.NearestWeight.IsExactDay);
    }

    [Fact]
    public async Task GetProgressPhotoFile_ReturnsStreamForOwnerAndRejectsOtherUsers()
    {
        ProgressPhoto photo = ProgressPhoto.Create(_userId, Now, PhotoPose.Front, 128, 512, Now);
        _photos.GetByIdAsync(photo.Id, Arg.Any<CancellationToken>()).Returns(photo);
        using var stream = Blob(512);
        _storage.OpenReadAsync(photo.StorageKey, PhotoFileVariant.View, Arg.Any<CancellationToken>()).Returns(stream);

        var handler = new GetProgressPhotoFileQueryHandler(_photos, _storage);

        ProgressPhotoFileResponse file = await handler.HandleAsync(
            new GetProgressPhotoFileQuery(photo.Id, _userId, PhotoFileVariant.View));

        Assert.Same(stream, file.Content);
        Assert.Equal(512, file.SizeBytes);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.HandleAsync(new GetProgressPhotoFileQuery(photo.Id, Guid.CreateVersion7(), PhotoFileVariant.View)));
    }

    [Fact]
    public async Task GetProgressPhotoFile_WhenFileMissingOnDisk_ThrowsNotFound()
    {
        ProgressPhoto photo = ProgressPhoto.Create(_userId, Now, PhotoPose.Front, 128, 512, Now);
        _photos.GetByIdAsync(photo.Id, Arg.Any<CancellationToken>()).Returns(photo);
        _storage.OpenReadAsync(photo.StorageKey, PhotoFileVariant.Thumb, Arg.Any<CancellationToken>()).Returns((Stream?)null);

        var handler = new GetProgressPhotoFileQueryHandler(_photos, _storage);

        await Assert.ThrowsAsync<PhotoFileNotFoundApplicationException>(() =>
            handler.HandleAsync(new GetProgressPhotoFileQuery(photo.Id, _userId, PhotoFileVariant.Thumb)));
    }
}
