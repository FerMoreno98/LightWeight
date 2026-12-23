using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.BodyMetrics.Domain.Events;
using LightWeight.BodyMetrics.Domain.Exceptions;
using LightWeight.BodyMetrics.Domain.ValueObjects;
using LightWeight.shared.BuildingBlocks;

namespace LightWeight.BodyMetrics.Domain.Aggregates;

/// <summary>Estimated or measured body fat percentage of a user at a moment, with its source and optional reliability metadata</summary>
public sealed class BodyFatMeasurement : AggregateRoot<Guid>
{
    /// <summary>Lowest body fat percentage accepted (catches typing/model errors)</summary>
    public const decimal MinPercentageValue = 3m;
    /// <summary>Highest body fat percentage accepted (catches typing/model errors)</summary>
    public const decimal MaxPercentageValue = 60m;
    public const int MinReliabilityScore = 0;
    public const int MaxReliabilityScore = 100;
    public const int MaxNotesLength = 800;

    private BodyFatMeasurement
    (
        Guid id,
        Guid userId,
        decimal percentage,
        BodyFatSource source,
        decimal? minPercentage,
        decimal? maxPercentage,
        int? reliabilityScore,
        string? notes,
        DateTime measuredAt
    ) : base(id)
    {
        UserId = userId;
        Percentage = percentage;
        Source = source;
        MinPercentage = minPercentage;
        MaxPercentage = maxPercentage;
        ReliabilityScore = reliabilityScore;
        Notes = notes;
        MeasuredAt = measuredAt;
    }

    public Guid UserId { get; private set; }
    /// <summary>Body fat percentage (3..60)</summary>
    public decimal Percentage { get; private set; }
    /// <summary>Method used to obtain this measurement</summary>
    public BodyFatSource Source { get; private set; }
    /// <summary>Optional lower bound of the estimated range (%)</summary>
    public decimal? MinPercentage { get; private set; }
    /// <summary>Optional upper bound of the estimated range (%)</summary>
    public decimal? MaxPercentage { get; private set; }
    /// <summary>Optional reliability score (0..100), e.g. from visual AI estimation</summary>
    public int? ReliabilityScore { get; private set; }
    /// <summary>Optional explanation or comparison notes (e.g. lighting/mirror caveats)</summary>
    public string? Notes { get; private set; }
    /// <summary>When the measurement was taken (UTC)</summary>
    public DateTime MeasuredAt { get; private set; }

    /// <summary>Registers a body fat percentage measurement of a user</summary>
    public static BodyFatMeasurement Create
    (
        Guid userId,
        decimal percentage,
        BodyFatSource source,
        DateTime measuredAt,
        DateTime now,
        decimal? minPercentage = null,
        decimal? maxPercentage = null,
        int? reliabilityScore = null,
        string? notes = null
    )
    {
        MeasurementRules.EnsureUser(userId);
        string? normalizedNotes = NormalizeNotes(notes);
        EnsureValid(percentage, source, minPercentage, maxPercentage, reliabilityScore, normalizedNotes, measuredAt, now);

        var measurement = new BodyFatMeasurement
        (
            Guid.CreateVersion7(),
            userId,
            percentage,
            source,
            minPercentage,
            maxPercentage,
            reliabilityScore,
            normalizedNotes,
            measuredAt
        );
        measurement.RaiseDomainEvent(new BodyFatRegisteredDomainEvent
        (
            measurement.Id,
            userId,
            percentage,
            source,
            minPercentage,
            maxPercentage,
            reliabilityScore,
            normalizedNotes,
            measuredAt
        ));
        return measurement;
    }

    /// <summary>Replaces the values and/or the date of the measurement</summary>
    public void Correct
    (
        decimal percentage,
        BodyFatSource source,
        DateTime measuredAt,
        DateTime now,
        decimal? minPercentage = null,
        decimal? maxPercentage = null,
        int? reliabilityScore = null,
        string? notes = null
    )
    {
        string? normalizedNotes = NormalizeNotes(notes);
        EnsureValid(percentage, source, minPercentage, maxPercentage, reliabilityScore, normalizedNotes, measuredAt, now);

        Percentage = percentage;
        Source = source;
        MinPercentage = minPercentage;
        MaxPercentage = maxPercentage;
        ReliabilityScore = reliabilityScore;
        Notes = normalizedNotes;
        MeasuredAt = measuredAt;

        RaiseDomainEvent(new BodyFatCorrectedDomainEvent
        (
            Id,
            UserId,
            percentage,
            source,
            minPercentage,
            maxPercentage,
            reliabilityScore,
            normalizedNotes,
            measuredAt
        ));
    }

    /// <summary>Records that the measurement is deleted. The repository removes it when saving</summary>
    public void Delete()
    {
        RaiseDomainEvent(new BodyFatDeletedDomainEvent(Id, UserId, MeasuredAt));
    }

    private static string? NormalizeNotes(string? notes)
        => string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

    private static void EnsureValid
    (
        decimal percentage,
        BodyFatSource source,
        decimal? minPercentage,
        decimal? maxPercentage,
        int? reliabilityScore,
        string? normalizedNotes,
        DateTime measuredAt,
        DateTime now
    )
    {
        if (percentage < MinPercentageValue || percentage > MaxPercentageValue)
            throw new MeasureOutOfRangeDomainException(nameof(Percentage), MinPercentageValue, MaxPercentageValue);

        if (!System.Enum.IsDefined(source))
            throw new InvalidBodyFatSourceDomainException();

        if (minPercentage.HasValue != maxPercentage.HasValue)
            throw new InvalidBodyFatRangeDomainException("Both MinPercentage and MaxPercentage must be provided together");

        if (minPercentage.HasValue && maxPercentage.HasValue)
        {
            if (minPercentage.Value < MinPercentageValue || minPercentage.Value > MaxPercentageValue)
                throw new MeasureOutOfRangeDomainException(nameof(MinPercentage), MinPercentageValue, MaxPercentageValue);
            if (maxPercentage.Value < MinPercentageValue || maxPercentage.Value > MaxPercentageValue)
                throw new MeasureOutOfRangeDomainException(nameof(MaxPercentage), MinPercentageValue, MaxPercentageValue);
            if (minPercentage.Value > percentage || percentage > maxPercentage.Value)
                throw new InvalidBodyFatRangeDomainException("MinPercentage must be <= Percentage and Percentage must be <= MaxPercentage");
        }

        if (reliabilityScore.HasValue && (reliabilityScore.Value < MinReliabilityScore || reliabilityScore.Value > MaxReliabilityScore))
            throw new MeasureOutOfRangeDomainException(nameof(ReliabilityScore), MinReliabilityScore, MaxReliabilityScore);

        if (normalizedNotes is not null && normalizedNotes.Length > MaxNotesLength)
            throw new BodyFatNotesTooLongDomainException(MaxNotesLength);

        MeasurementRules.EnsureNotInTheFuture(measuredAt, now);
    }
}
