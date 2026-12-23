using LightWeight.BodyMetrics.Application.AI;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.EstimateBodyFatFromPhotos;
using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatEstimationQuota;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.shared.Types;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace LightWeight.BodyMetrics.UnitTests.Application;

public class BodyFatEstimationTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime MonthStart = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly CheckInDate = new(2026, 12, 23);

    private readonly IBodyFatVisionEstimator _estimator = Substitute.For<IBodyFatVisionEstimator>();
    private readonly IBodyFatEstimationUsageStore _usageStore = Substitute.For<IBodyFatEstimationUsageStore>();
    private readonly IWeightMeasurementRepository _weights = Substitute.For<IWeightMeasurementRepository>();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly BodyFatAiOptions _options = new()
    {
        ApiKey = "test-key",
        Model = "claude-sonnet-5-6",
        MonthlyUserQuota = 2,
        MonthlyGlobalQuota = 200,
        MaxHourlyAttemptsPerUser = 6,
        MaxImageBytes = 1_500_000
    };
    private readonly Guid _userId = Guid.CreateVersion7();

    public BodyFatEstimationTests()
    {
        _clock.UtcNow.Returns(Now);
        _estimator.IsConfigured.Returns(true);
        _estimator.ModelName.Returns("claude-sonnet-5-6");
        _usageStore.CountUserConsumedSinceAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(0);
        _usageStore.CountGlobalConsumedSinceAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(0);
        _usageStore.CountUserAttemptsSinceAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(0);
        _weights.GetInDateRangeAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([]);
    }

    private static BodyFatEstimationPhoto Photo(PhotoPose pose, string mediaType = "image/jpeg", int size = 128)
        => new(pose, new byte[size], mediaType);

    private EstimateBodyFatFromPhotosCommandHandler CreateHandler()
        => new(_estimator, _usageStore, _weights, _options, _clock);

    // ---------------------------------------------------------------- Quota query

    [Fact]
    public async Task GetQuota_WhenDisabled_ReturnsDisabledAndZeroRemaining()
    {
        _estimator.IsConfigured.Returns(false);
        var handler = new GetBodyFatEstimationQuotaQueryHandler(_estimator, _usageStore, _options, _clock);

        BodyFatEstimationQuotaResponse result = await handler.HandleAsync(new GetBodyFatEstimationQuotaQuery(_userId));

        Assert.False(result.IsEnabled);
        Assert.Equal(2, result.MonthlyLimit);
        Assert.Equal(0, result.RemainingThisMonth);
        Assert.False(result.GlobalQuotaAvailable);
        Assert.Equal(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc), result.ResetsAtUtc);
    }

    [Fact]
    public async Task GetQuota_WhenEnabled_ReturnsRemainingAndResetDate()
    {
        _usageStore.CountUserConsumedSinceAsync(_userId, MonthStart, Arg.Any<CancellationToken>()).Returns(1);
        _usageStore.CountGlobalConsumedSinceAsync(MonthStart, Arg.Any<CancellationToken>()).Returns(42);
        var handler = new GetBodyFatEstimationQuotaQueryHandler(_estimator, _usageStore, _options, _clock);

        BodyFatEstimationQuotaResponse result = await handler.HandleAsync(new GetBodyFatEstimationQuotaQuery(_userId));

        Assert.True(result.IsEnabled);
        Assert.Equal(2, result.MonthlyLimit);
        Assert.Equal(1, result.UsedThisMonth);
        Assert.Equal(1, result.RemainingThisMonth);
        Assert.True(result.GlobalQuotaAvailable);
        Assert.Equal(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc), result.ResetsAtUtc);
    }

    [Fact]
    public async Task GetQuota_WhenGlobalCapReached_ReturnsZeroRemaining()
    {
        _usageStore.CountGlobalConsumedSinceAsync(MonthStart, Arg.Any<CancellationToken>()).Returns(200);
        var handler = new GetBodyFatEstimationQuotaQueryHandler(_estimator, _usageStore, _options, _clock);

        BodyFatEstimationQuotaResponse result = await handler.HandleAsync(new GetBodyFatEstimationQuotaQuery(_userId));

        Assert.True(result.IsEnabled);
        Assert.False(result.GlobalQuotaAvailable);
        Assert.Equal(0, result.RemainingThisMonth);
    }

    // ---------------------------------------------------------------- Estimation command

    [Fact]
    public async Task Estimate_WhenDisabled_ThrowsServiceUnavailable()
    {
        _estimator.IsConfigured.Returns(false);
        var command = new EstimateBodyFatFromPhotosCommand(_userId, Sex.Male, CheckInDate, [Photo(PhotoPose.Front)]);

        await Assert.ThrowsAsync<BodyFatAiDisabledApplicationException>(() => CreateHandler().HandleAsync(command));
        await _estimator.DidNotReceive().EstimateAsync(Arg.Any<BodyFatVisionEstimationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Estimate_WhenUserQuotaExhausted_ThrowsTooManyRequestsWithoutCallingEstimator()
    {
        _usageStore.CountUserConsumedSinceAsync(_userId, MonthStart, Arg.Any<CancellationToken>()).Returns(2);
        var command = new EstimateBodyFatFromPhotosCommand(_userId, Sex.Male, CheckInDate, [Photo(PhotoPose.Front)]);

        await Assert.ThrowsAsync<BodyFatEstimationQuotaExceededApplicationException>(() => CreateHandler().HandleAsync(command));
        await _estimator.DidNotReceive().EstimateAsync(Arg.Any<BodyFatVisionEstimationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Estimate_WhenGlobalQuotaExhausted_ThrowsTooManyRequestsWithoutCallingEstimator()
    {
        _usageStore.CountGlobalConsumedSinceAsync(MonthStart, Arg.Any<CancellationToken>()).Returns(200);
        var command = new EstimateBodyFatFromPhotosCommand(_userId, Sex.Male, CheckInDate, [Photo(PhotoPose.Front)]);

        await Assert.ThrowsAsync<BodyFatEstimationQuotaExceededApplicationException>(() => CreateHandler().HandleAsync(command));
        await _estimator.DidNotReceive().EstimateAsync(Arg.Any<BodyFatVisionEstimationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Estimate_WhenHourlyAntiSpamCapReached_ThrowsTooManyRequests()
    {
        _usageStore.CountUserAttemptsSinceAsync(_userId, Now.AddHours(-1), Arg.Any<CancellationToken>()).Returns(6);
        var command = new EstimateBodyFatFromPhotosCommand(_userId, Sex.Male, CheckInDate, [Photo(PhotoPose.Front)]);

        await Assert.ThrowsAsync<BodyFatEstimationQuotaExceededApplicationException>(() => CreateHandler().HandleAsync(command));
        await _estimator.DidNotReceive().EstimateAsync(Arg.Any<BodyFatVisionEstimationRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Estimate_ValidPhotosWithPreviousCheckIn_PassesNearestWeightsRecordsUsageAndReturnsNormalizedResult()
    {
        // Arrange
        DateOnly prevDate = new(2026, 11, 25);
        _weights.GetInDateRangeAsync(
                _userId,
                Arg.Is<DateTime>(d => d.Month == 12),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns([
                WeightMeasurement.Create(_userId, 81.4m, new DateTime(2026, 12, 20, 8, 0, 0, DateTimeKind.Utc), Now),
                WeightMeasurement.Create(_userId, 80.2m, new DateTime(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc), Now)
            ]);
        _weights.GetInDateRangeAsync(
                _userId,
                Arg.Is<DateTime>(d => d.Month == 11),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns([
                WeightMeasurement.Create(_userId, 82.0m, new DateTime(2026, 11, 25, 8, 0, 0, DateTimeKind.Utc), Now)
            ]);

        _estimator.EstimateAsync(Arg.Any<BodyFatVisionEstimationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BodyFatVisionEstimationResult(
                Estimable: true,
                EstimatedPercentage: 14.84m,
                MinPercentage: 13.5m,
                MaxPercentage: 16.5m,
                ReliabilityScore: 76,
                Explanation: "  Buena definición abdominal  ",
                ComparisonNotes: "En el anterior registro el espejo era diferente",
                QualityIssues: ["Espejo distinto al anterior"],
                RejectionReason: null,
                InputTokens: 6400,
                OutputTokens: 980));

        var command = new EstimateBodyFatFromPhotosCommand(
            _userId,
            Sex.Male,
            CheckInDate,
            [Photo(PhotoPose.Front), Photo(PhotoPose.Side), Photo(PhotoPose.Back)],
            prevDate,
            15.8m,
            [Photo(PhotoPose.Front)]);

        // Act
        EstimateBodyFatFromPhotosResponse result = await CreateHandler().HandleAsync(command);

        // Assert
        Assert.True(result.Estimable);
        Assert.Equal(14.8m, result.EstimatedPercentage);
        Assert.Equal(13.5m, result.MinPercentage);
        Assert.Equal(16.5m, result.MaxPercentage);
        Assert.Equal(76, result.ReliabilityScore);
        Assert.Equal("Buena definición abdominal", result.Explanation);
        Assert.Equal("En el anterior registro el espejo era diferente", result.ComparisonNotes);
        Assert.Equal(["Espejo distinto al anterior"], result.QualityIssues);
        Assert.Null(result.RejectionReason);
        Assert.Equal(1, result.RemainingThisMonth);

        await _estimator.Received(1).EstimateAsync(
            Arg.Is<BodyFatVisionEstimationRequest>(r =>
                r.Sex == Sex.Male &&
                r.CurrentWeightKg == 80.2m &&
                r.CurrentPhotos.Count == 3 &&
                r.PreviousCheckIn != null &&
                r.PreviousCheckIn.Date == prevDate &&
                r.PreviousCheckIn.Percentage == 15.8m &&
                r.PreviousCheckIn.WeightKg == 82.0m &&
                r.PreviousCheckIn.Photos.Count == 1),
            Arg.Any<CancellationToken>());

        await _usageStore.Received(1).RecordAttemptAsync(
            Arg.Is<BodyFatEstimationUsageRecord>(u =>
                u.UserId == _userId &&
                u.RequestedAtUtc == Now &&
                u.Model == "claude-sonnet-5-6" &&
                u.Succeeded &&
                u.Estimable &&
                u.InputTokens == 6400 &&
                u.OutputTokens == 980),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Estimate_WhenModelSaysNotEstimable_DoesNotConsumeUserMonthlyQuota()
    {
        _estimator.EstimateAsync(Arg.Any<BodyFatVisionEstimationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new BodyFatVisionEstimationResult(
                Estimable: false,
                EstimatedPercentage: null,
                MinPercentage: null,
                MaxPercentage: null,
                ReliabilityScore: null,
                Explanation: null,
                ComparisonNotes: null,
                QualityIssues: ["Ropa holgada"],
                RejectionReason: "La sudadera impide valorar la composición corporal.",
                InputTokens: 3200,
                OutputTokens: 310));

        var command = new EstimateBodyFatFromPhotosCommand(_userId, Sex.Female, CheckInDate, [Photo(PhotoPose.Front)]);

        EstimateBodyFatFromPhotosResponse result = await CreateHandler().HandleAsync(command);

        Assert.False(result.Estimable);
        Assert.Equal("La sudadera impide valorar la composición corporal.", result.RejectionReason);
        Assert.Equal(2, result.RemainingThisMonth);
        await _usageStore.Received(1).RecordAttemptAsync(
            Arg.Is<BodyFatEstimationUsageRecord>(u => u.Succeeded && !u.Estimable),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Estimate_WhenProviderFails_RecordsFailedAttemptAndRethrows()
    {
        _estimator.EstimateAsync(Arg.Any<BodyFatVisionEstimationRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new BodyFatAiProviderApplicationException("Timeout"));

        var command = new EstimateBodyFatFromPhotosCommand(_userId, Sex.Male, CheckInDate, [Photo(PhotoPose.Front)]);

        await Assert.ThrowsAsync<BodyFatAiProviderApplicationException>(() => CreateHandler().HandleAsync(command));
        await _usageStore.Received(1).RecordAttemptAsync(
            Arg.Is<BodyFatEstimationUsageRecord>(u => !u.Succeeded && !u.Estimable && u.InputTokens == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Estimate_WithDuplicatePosesOrUnsupportedMediaType_ThrowsBeforeCallingEstimator()
    {
        var duplicate = new EstimateBodyFatFromPhotosCommand(
            _userId, Sex.Male, CheckInDate, [Photo(PhotoPose.Front), Photo(PhotoPose.Front)]);
        await Assert.ThrowsAsync<InvalidBodyFatEstimationPhotosApplicationException>(() => CreateHandler().HandleAsync(duplicate));

        var badMime = new EstimateBodyFatFromPhotosCommand(
            _userId, Sex.Male, CheckInDate, [Photo(PhotoPose.Front, mediaType: "application/pdf")]);
        await Assert.ThrowsAsync<InvalidBodyFatEstimationPhotosApplicationException>(() => CreateHandler().HandleAsync(badMime));

        await _estimator.DidNotReceive().EstimateAsync(Arg.Any<BodyFatVisionEstimationRequest>(), Arg.Any<CancellationToken>());
    }
}
