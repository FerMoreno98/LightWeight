using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.shared.BuildingBlocks;

namespace LightWeight.BodyMetrics.Domain.Events;

/// <summary>A body fat percentage measurement has been registered</summary>
public sealed record BodyFatRegisteredDomainEvent(
    Guid MeasurementId,
    Guid UserId,
    decimal Percentage,
    BodyFatSource Source,
    decimal? MinPercentage,
    decimal? MaxPercentage,
    int? ReliabilityScore,
    string? Notes,
    DateTime MeasuredAt) : DomainEvent;

/// <summary>A registered body fat percentage measurement has been corrected; it carries the new values</summary>
public sealed record BodyFatCorrectedDomainEvent(
    Guid MeasurementId,
    Guid UserId,
    decimal Percentage,
    BodyFatSource Source,
    decimal? MinPercentage,
    decimal? MaxPercentage,
    int? ReliabilityScore,
    string? Notes,
    DateTime MeasuredAt) : DomainEvent;

/// <summary>A registered body fat percentage measurement has been deleted</summary>
public sealed record BodyFatDeletedDomainEvent(Guid MeasurementId, Guid UserId, DateTime MeasuredAt) : DomainEvent;
