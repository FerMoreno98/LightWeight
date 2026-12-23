using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatHistory;
using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.BodyMetrics.Domain.Exceptions;

namespace LightWeight.BodyMetrics.Api.DTOs;

/// <summary>Body fat percentage measurement and its source (MeasuredAt in UTC; optional uncertainty and notes)</summary>
public sealed record BodyFatRequest(
    DateTime MeasuredAt,
    decimal Percentage,
    string Source,
    decimal? MinPercentage = null,
    decimal? MaxPercentage = null,
    int? ReliabilityScore = null,
    string? Notes = null);

public sealed record BodyFatApiResponse(
    Guid Id,
    DateTime MeasuredAt,
    decimal Percentage,
    string Source,
    decimal? MinPercentage,
    decimal? MaxPercentage,
    int? ReliabilityScore,
    string? Notes)
{
    public static BodyFatApiResponse From(BodyFatResponse response) => new(
        response.Id,
        response.MeasuredAt,
        response.Percentage,
        BodyFatApiParsing.FormatSource(response.Source),
        response.MinPercentage,
        response.MaxPercentage,
        response.ReliabilityScore,
        response.Notes);
}

/// <summary>Strict string ↔ enum parsing for body fat HTTP contracts</summary>
public static class BodyFatApiParsing
{
    public static BodyFatSource ParseSource(string? rawSource)
    {
        if (string.IsNullOrWhiteSpace(rawSource) || int.TryParse(rawSource, out _))
            throw new InvalidBodyFatSourceDomainException();

        if (!Enum.TryParse<BodyFatSource>(rawSource.Trim(), ignoreCase: true, out BodyFatSource source) || !Enum.IsDefined(source))
            throw new InvalidBodyFatSourceDomainException();

        return source;
    }

    public static string FormatSource(BodyFatSource source) => source switch
    {
        BodyFatSource.PhotoAi => nameof(BodyFatSource.PhotoAi),
        BodyFatSource.Bioimpedance => nameof(BodyFatSource.Bioimpedance),
        BodyFatSource.Dexa => nameof(BodyFatSource.Dexa),
        BodyFatSource.Manual => nameof(BodyFatSource.Manual),
        _ => throw new InvalidBodyFatSourceDomainException()
    };

    public static Sex ParseSex(string? rawSex)
    {
        if (string.IsNullOrWhiteSpace(rawSex) || int.TryParse(rawSex, out _))
            throw new InvalidBodyFatEstimationPhotosApplicationException("Debes indicar un sexo válido ('Male' o 'Female')");

        if (!Enum.TryParse<Sex>(rawSex.Trim(), ignoreCase: true, out Sex sex) || !Enum.IsDefined(sex))
            throw new InvalidBodyFatEstimationPhotosApplicationException("Debes indicar un sexo válido ('Male' o 'Female')");

        return sex;
    }
}
