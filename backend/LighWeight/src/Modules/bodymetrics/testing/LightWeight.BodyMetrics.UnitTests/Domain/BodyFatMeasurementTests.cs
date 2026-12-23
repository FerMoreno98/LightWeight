using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.BodyMetrics.Domain.Events;
using LightWeight.BodyMetrics.Domain.Exceptions;

namespace LightWeight.BodyMetrics.UnitTests.Domain;

public class BodyFatMeasurementTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(3, BodyFatSource.Dexa)]
    [InlineData(15.2, BodyFatSource.PhotoAi)]
    [InlineData(22.5, BodyFatSource.Bioimpedance)]
    [InlineData(60, BodyFatSource.Manual)]
    public void Create_WithValidValues_RegistersItAndRaisesTheEvent(double percentage, BodyFatSource source)
    {
        // Arrange
        Guid userId = Guid.CreateVersion7();
        DateTime measuredAt = Now.AddHours(-1);

        // Act
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(userId, (decimal)percentage, source, measuredAt, Now);

        // Assert
        Assert.Equal(userId, measurement.UserId);
        Assert.Equal((decimal)percentage, measurement.Percentage);
        Assert.Equal(source, measurement.Source);
        Assert.Null(measurement.MinPercentage);
        Assert.Null(measurement.MaxPercentage);
        Assert.Null(measurement.ReliabilityScore);
        Assert.Null(measurement.Notes);
        Assert.Equal(measuredAt, measurement.MeasuredAt);

        var @event = Assert.IsType<BodyFatRegisteredDomainEvent>(Assert.Single(measurement.DomainEvents));
        Assert.Equal(measurement.Id, @event.MeasurementId);
        Assert.Equal(userId, @event.UserId);
        Assert.Equal((decimal)percentage, @event.Percentage);
        Assert.Equal(source, @event.Source);
        Assert.Equal(measuredAt, @event.MeasuredAt);
    }

    [Fact]
    public void Create_WithRangeReliabilityAndNotes_StoresNormalizedMetadataAndRaisesEvent()
    {
        // Arrange
        Guid userId = Guid.CreateVersion7();

        // Act
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(
            userId,
            15.2m,
            BodyFatSource.PhotoAi,
            Now,
            Now,
            minPercentage: 13.5m,
            maxPercentage: 17.0m,
            reliabilityScore: 76,
            notes: "  En el registro anterior el espejo era diferente  ");

        // Assert
        Assert.Equal(13.5m, measurement.MinPercentage);
        Assert.Equal(17.0m, measurement.MaxPercentage);
        Assert.Equal(76, measurement.ReliabilityScore);
        Assert.Equal("En el registro anterior el espejo era diferente", measurement.Notes);

        var @event = Assert.IsType<BodyFatRegisteredDomainEvent>(Assert.Single(measurement.DomainEvents));
        Assert.Equal(13.5m, @event.MinPercentage);
        Assert.Equal(17.0m, @event.MaxPercentage);
        Assert.Equal(76, @event.ReliabilityScore);
        Assert.Equal("En el registro anterior el espejo era diferente", @event.Notes);
    }

    [Fact]
    public void Create_WithWhitespaceOnlyNotes_StoresNull()
    {
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(
            Guid.CreateVersion7(), 15m, BodyFatSource.Manual, Now, Now, notes: "   \t  ");

        Assert.Null(measurement.Notes);
    }

    [Theory]
    [InlineData(2.9)]
    [InlineData(60.1)]
    [InlineData(0)]
    [InlineData(-10)]
    public void Create_WithPercentageOutOfRange_ThrowsDomainException(double percentage)
    {
        Assert.Throws<MeasureOutOfRangeDomainException>(() =>
            BodyFatMeasurement.Create(Guid.CreateVersion7(), (decimal)percentage, BodyFatSource.Manual, Now, Now));
    }

    [Fact]
    public void Create_WithUndefinedSource_ThrowsDomainException()
    {
        Assert.Throws<InvalidBodyFatSourceDomainException>(() =>
            BodyFatMeasurement.Create(Guid.CreateVersion7(), 15m, (BodyFatSource)99, Now, Now));
    }

    [Fact]
    public void Create_WithOnlyOneRangeBound_ThrowsDomainException()
    {
        Assert.Throws<InvalidBodyFatRangeDomainException>(() =>
            BodyFatMeasurement.Create(Guid.CreateVersion7(), 15m, BodyFatSource.PhotoAi, Now, Now, minPercentage: 13m));

        Assert.Throws<InvalidBodyFatRangeDomainException>(() =>
            BodyFatMeasurement.Create(Guid.CreateVersion7(), 15m, BodyFatSource.PhotoAi, Now, Now, maxPercentage: 17m));
    }

    [Theory]
    [InlineData(16, 15, 18)] // min > percentage
    [InlineData(12, 15, 14)] // percentage > max
    [InlineData(18, 15, 12)] // inverted
    public void Create_WhenPercentageOutsideRangeBounds_ThrowsDomainException(double min, double percentage, double max)
    {
        Assert.Throws<InvalidBodyFatRangeDomainException>(() =>
            BodyFatMeasurement.Create(Guid.CreateVersion7(), (decimal)percentage, BodyFatSource.PhotoAi, Now, Now, (decimal)min, (decimal)max));
    }

    [Theory]
    [InlineData(2.5, 15, 18)]
    [InlineData(12, 15, 61)]
    public void Create_WithRangeBoundOutOfAllowedLimits_ThrowsDomainException(double min, double percentage, double max)
    {
        Assert.Throws<MeasureOutOfRangeDomainException>(() =>
            BodyFatMeasurement.Create(Guid.CreateVersion7(), (decimal)percentage, BodyFatSource.PhotoAi, Now, Now, (decimal)min, (decimal)max));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Create_WithReliabilityScoreOutOfRange_ThrowsDomainException(int score)
    {
        Assert.Throws<MeasureOutOfRangeDomainException>(() =>
            BodyFatMeasurement.Create(Guid.CreateVersion7(), 15m, BodyFatSource.PhotoAi, Now, Now, reliabilityScore: score));
    }

    [Fact]
    public void Create_WithNotesExceedingMaxLength_ThrowsDomainException()
    {
        string tooLong = new('a', BodyFatMeasurement.MaxNotesLength + 1);
        Assert.Throws<BodyFatNotesTooLongDomainException>(() =>
            BodyFatMeasurement.Create(Guid.CreateVersion7(), 15m, BodyFatSource.PhotoAi, Now, Now, notes: tooLong));
    }

    [Fact]
    public void Create_MeasuredInTheFuture_ThrowsDomainException()
    {
        Assert.Throws<MeasuredInTheFutureDomainException>(() =>
            BodyFatMeasurement.Create(Guid.CreateVersion7(), 15m, BodyFatSource.Manual, Now.AddMinutes(6), Now));
    }

    [Fact]
    public void Create_WithinClockTolerance_IsValid()
    {
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(
            Guid.CreateVersion7(), 15m, BodyFatSource.Manual, Now.AddMinutes(4), Now);
        Assert.Equal(Now.AddMinutes(4), measurement.MeasuredAt);
    }

    [Fact]
    public void Create_WithEmptyUserId_ThrowsDomainException()
    {
        Assert.Throws<UserIdEmptyDomainException>(() =>
            BodyFatMeasurement.Create(Guid.Empty, 15m, BodyFatSource.Manual, Now, Now));
    }

    [Fact]
    public void Correct_ReplacesTheValuesAndRaisesTheEvent()
    {
        // Arrange
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(
            Guid.CreateVersion7(), 16m, BodyFatSource.PhotoAi, Now.AddDays(-1), Now, 14m, 18m, 70, "nota inicial");
        measurement.ClearDomainEvents();
        DateTime newDate = Now.AddDays(-2);

        // Act
        measurement.Correct(15.5m, BodyFatSource.Dexa, newDate, Now, minPercentage: null, maxPercentage: null, reliabilityScore: 95, notes: "DEXA clínica");

        // Assert
        Assert.Equal(15.5m, measurement.Percentage);
        Assert.Equal(BodyFatSource.Dexa, measurement.Source);
        Assert.Null(measurement.MinPercentage);
        Assert.Null(measurement.MaxPercentage);
        Assert.Equal(95, measurement.ReliabilityScore);
        Assert.Equal("DEXA clínica", measurement.Notes);
        Assert.Equal(newDate, measurement.MeasuredAt);

        var @event = Assert.IsType<BodyFatCorrectedDomainEvent>(Assert.Single(measurement.DomainEvents));
        Assert.Equal(measurement.Id, @event.MeasurementId);
        Assert.Equal(15.5m, @event.Percentage);
        Assert.Equal(BodyFatSource.Dexa, @event.Source);
        Assert.Equal(95, @event.ReliabilityScore);
        Assert.Equal("DEXA clínica", @event.Notes);
        Assert.Equal(newDate, @event.MeasuredAt);
    }

    [Fact]
    public void Correct_WithInvalidValue_ThrowsDomainExceptionAndKeepsTheValues()
    {
        // Arrange
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(
            Guid.CreateVersion7(), 16m, BodyFatSource.PhotoAi, Now, Now, 14m, 18m, 75, "ok");

        // Act & Assert
        Assert.Throws<MeasureOutOfRangeDomainException>(() =>
            measurement.Correct(90m, BodyFatSource.Manual, Now, Now));
        Assert.Equal(16m, measurement.Percentage);
        Assert.Equal(BodyFatSource.PhotoAi, measurement.Source);
        Assert.Equal(75, measurement.ReliabilityScore);
    }

    [Fact]
    public void Delete_RaisesTheEvent()
    {
        // Arrange
        BodyFatMeasurement measurement = BodyFatMeasurement.Create(Guid.CreateVersion7(), 15m, BodyFatSource.PhotoAi, Now, Now);
        measurement.ClearDomainEvents();

        // Act
        measurement.Delete();

        // Assert
        var @event = Assert.IsType<BodyFatDeletedDomainEvent>(Assert.Single(measurement.DomainEvents));
        Assert.Equal(measurement.Id, @event.MeasurementId);
        Assert.Equal(measurement.UserId, @event.UserId);
        Assert.Equal(Now, @event.MeasuredAt);
    }
}
