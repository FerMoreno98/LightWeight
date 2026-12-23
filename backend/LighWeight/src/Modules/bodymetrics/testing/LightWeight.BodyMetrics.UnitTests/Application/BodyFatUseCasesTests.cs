using LightWeight.BodyMetrics.Application.Commands.BodyFat.CorrectBodyFat;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.DeleteBodyFat;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.RegisterBodyFat;
using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatHistory;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.BodyMetrics.Domain.Events;
using LightWeight.BodyMetrics.Domain.Exceptions;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.shared.Types;
using NSubstitute;

namespace LightWeight.BodyMetrics.UnitTests.Application;

public class BodyFatUseCasesTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc);

    private readonly IBodyFatMeasurementRepository _repository = Substitute.For<IBodyFatMeasurementRepository>();
    private readonly IBodyMetricsUnitOfWork _UOW = Substitute.For<IBodyMetricsUnitOfWork>();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly Guid _userId = Guid.CreateVersion7();

    public BodyFatUseCasesTests()
    {
        _clock.UtcNow.Returns(Now);
    }

    [Fact]
    public async Task RegisterBodyFat_AddsTheMeasurementAndSaves()
    {
        // Arrange
        var handler = new RegisterBodyFatCommandHandler(_repository, _UOW, _clock);
        var command = new RegisterBodyFatCommand(
            _userId, 15.2m, BodyFatSource.PhotoAi, Now.AddHours(-2), 13.5m, 17.0m, 78, "Buena iluminación");

        // Act
        Guid id = await handler.HandleAsync(command, default);

        // Assert
        await _repository.Received(1).AddAsync(
            Arg.Is<BodyFatMeasurement>(b =>
                b.Id == id &&
                b.UserId == _userId &&
                b.Percentage == 15.2m &&
                b.Source == BodyFatSource.PhotoAi &&
                b.MinPercentage == 13.5m &&
                b.MaxPercentage == 17.0m &&
                b.ReliabilityScore == 78 &&
                b.Notes == "Buena iluminación" &&
                b.MeasuredAt == Now.AddHours(-2)),
            Arg.Any<CancellationToken>());
        await _UOW.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterBodyFat_WithDateWithoutZone_NormalizesToUtc()
    {
        // Arrange
        var handler = new RegisterBodyFatCommandHandler(_repository, _UOW, _clock);
        var unspecified = new DateTime(2026, 12, 22, 7, 30, 0, DateTimeKind.Unspecified);

        // Act
        await handler.HandleAsync(new RegisterBodyFatCommand(_userId, 15m, BodyFatSource.Manual, unspecified), default);

        // Assert
        await _repository.Received(1).AddAsync(
            Arg.Is<BodyFatMeasurement>(b =>
                b.MeasuredAt.Kind == DateTimeKind.Utc &&
                b.MeasuredAt == new DateTime(2026, 12, 22, 7, 30, 0, DateTimeKind.Utc)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterBodyFat_InTheFuture_ThrowsDomainExceptionAndDoesNotSave()
    {
        var handler = new RegisterBodyFatCommandHandler(_repository, _UOW, _clock);

        await Assert.ThrowsAsync<MeasuredInTheFutureDomainException>(() =>
            handler.HandleAsync(new RegisterBodyFatCommand(_userId, 15m, BodyFatSource.Manual, Now.AddDays(1)), default));
        await _UOW.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void RegisterBodyFatValidator_ChecksUserAndDate(bool emptyUser, bool valid)
    {
        var command = new RegisterBodyFatCommand(emptyUser ? Guid.Empty : _userId, 15m, BodyFatSource.Manual, Now);
        Assert.Equal(valid, new RegisterBodyFatCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public async Task CorrectBodyFat_ChangesTheMeasurementAndSaves()
    {
        // Arrange
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(_userId, 16m, BodyFatSource.PhotoAi, Now, Now, 14m, 18m, 70, "old");
        _repository.GetByIdAsync(measurement.Id).Returns(measurement);
        var handler = new CorrectBodyFatCommandHandler(_repository, _UOW, _clock);

        // Act
        await handler.HandleAsync(
            new CorrectBodyFatCommand(measurement.Id, _userId, 15.1m, BodyFatSource.Bioimpedance, Now.AddDays(-1), null, null, 80, "updated"),
            default);

        // Assert
        Assert.Equal(15.1m, measurement.Percentage);
        Assert.Equal(BodyFatSource.Bioimpedance, measurement.Source);
        Assert.Null(measurement.MinPercentage);
        Assert.Null(measurement.MaxPercentage);
        Assert.Equal(80, measurement.ReliabilityScore);
        Assert.Equal("updated", measurement.Notes);
        Assert.Equal(Now.AddDays(-1), measurement.MeasuredAt);
        await _UOW.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CorrectBodyFat_OfAnotherUser_ThrowsUnauthorized()
    {
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(Guid.CreateVersion7(), 16m, BodyFatSource.Manual, Now, Now);
        _repository.GetByIdAsync(measurement.Id).Returns(measurement);
        var handler = new CorrectBodyFatCommandHandler(_repository, _UOW, _clock);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.HandleAsync(new CorrectBodyFatCommand(measurement.Id, _userId, 14m, BodyFatSource.Manual, Now), default));
        Assert.Equal(16m, measurement.Percentage);
        await _UOW.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CorrectBodyFat_NotFound_ThrowsApplicationException()
    {
        _repository.GetByIdAsync(Arg.Any<Guid>()).Returns((BodyFatMeasurement?)null);
        var handler = new CorrectBodyFatCommandHandler(_repository, _UOW, _clock);

        await Assert.ThrowsAsync<MeasurementNotFoundApplicationException>(() =>
            handler.HandleAsync(new CorrectBodyFatCommand(Guid.CreateVersion7(), _userId, 14m, BodyFatSource.Manual, Now), default));
    }

    [Fact]
    public async Task DeleteBodyFat_RaisesTheEventRemovesAndSaves()
    {
        // Arrange
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(_userId, 15m, BodyFatSource.PhotoAi, Now, Now);
        measurement.ClearDomainEvents();
        _repository.GetByIdAsync(measurement.Id).Returns(measurement);
        var handler = new DeleteBodyFatCommandHandler(_repository, _UOW);

        // Act
        await handler.HandleAsync(new DeleteBodyFatCommand(measurement.Id, _userId), default);

        // Assert
        Assert.IsType<BodyFatDeletedDomainEvent>(Assert.Single(measurement.DomainEvents));
        _repository.Received(1).Remove(measurement);
        await _UOW.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteBodyFat_OfAnotherUser_ThrowsUnauthorizedAndDoesNotRemove()
    {
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(Guid.CreateVersion7(), 15m, BodyFatSource.PhotoAi, Now, Now);
        _repository.GetByIdAsync(measurement.Id).Returns(measurement);
        var handler = new DeleteBodyFatCommandHandler(_repository, _UOW);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.HandleAsync(new DeleteBodyFatCommand(measurement.Id, _userId), default));
        _repository.DidNotReceive().Remove(Arg.Any<BodyFatMeasurement>());
    }

    [Fact]
    public async Task GetBodyFatHistory_ReturnsLatestTenMappedMeasurements()
    {
        // Arrange
        BodyFatMeasurement first = BodyFatMeasurement.Create(_userId, 14.8m, BodyFatSource.PhotoAi, Now, Now, 13.5m, 16.0m, 82, "Mismo espejo");
        BodyFatMeasurement second = BodyFatMeasurement.Create(_userId, 15.5m, BodyFatSource.Manual, Now.AddDays(-14), Now);
        _repository.GetLatestOfAUserAsync(_userId, GetBodyFatHistoryQuery.Count).Returns([first, second]);
        var handler = new GetBodyFatHistoryQueryHandler(_repository);

        // Act
        List<BodyFatResponse> result = await handler.HandleAsync(new GetBodyFatHistoryQuery(_userId), default);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal(first.Id, result[0].Id);
        Assert.Equal(14.8m, result[0].Percentage);
        Assert.Equal(BodyFatSource.PhotoAi, result[0].Source);
        Assert.Equal(13.5m, result[0].MinPercentage);
        Assert.Equal(16.0m, result[0].MaxPercentage);
        Assert.Equal(82, result[0].ReliabilityScore);
        Assert.Equal("Mismo espejo", result[0].Notes);
        Assert.Equal(second.Id, result[1].Id);
        Assert.Equal(BodyFatSource.Manual, result[1].Source);
    }
}
