using LightWeight.BodyMetrics.Application.Queries.Photos;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetPhotoVault;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoHistory;
using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.BodyMetrics.Domain.Exceptions;

namespace LightWeight.BodyMetrics.Api.DTOs;

/// <summary>Envelope-encryption vault parameters sent by the browser (Salt and WrappedKey are Base64 in JSON)</summary>
public sealed record PhotoVaultRequest(byte[] Salt, int Iterations, byte[] WrappedKey);

/// <summary>Date and pose update for an existing progress photo</summary>
public sealed record CorrectProgressPhotoRequest(DateTime TakenAt, string Pose);

/// <summary>Public vault metadata returned to the owner so the browser can derive and unwrap the photo key</summary>
public sealed record PhotoVaultApiResponse(
    byte[] Salt,
    int Iterations,
    byte[] WrappedKey,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static PhotoVaultApiResponse From(PhotoVaultResponse response) => new(
        response.Salt,
        response.Iterations,
        response.WrappedKey,
        response.CreatedAt,
        response.UpdatedAt);
}

public sealed record NearestWeightApiResponse(decimal Weight, DateTime MeasuredAt, bool IsExactDay)
{
    public static NearestWeightApiResponse? From(NearestWeightResponse? response) =>
        response is null ? null : new NearestWeightApiResponse(response.Weight, response.MeasuredAt, response.IsExactDay);
}

public sealed record PhotoItemApiResponse(
    Guid Id,
    DateTime TakenAt,
    string Pose,
    int ThumbSize,
    int ViewSize,
    DateTime UploadedAt)
{
    public static PhotoItemApiResponse From(PhotoItemResponse item) => new(
        item.Id,
        item.TakenAt,
        PhotoApiParsing.FormatPose(item.Pose),
        item.ThumbSize,
        item.ViewSize,
        item.UploadedAt);
}

public sealed record PhotoCheckInApiResponse(
    DateOnly Date,
    List<PhotoItemApiResponse> Photos,
    NearestWeightApiResponse? NearestWeight)
{
    public static PhotoCheckInApiResponse From(PhotoCheckInResponse checkIn) => new(
        checkIn.Date,
        checkIn.Photos.Select(PhotoItemApiResponse.From).ToList(),
        NearestWeightApiResponse.From(checkIn.NearestWeight));
}

public sealed record ProgressPhotoHistoryApiResponse(
    List<PhotoCheckInApiResponse> Sessions,
    int TotalSessions,
    bool HasMore)
{
    public static ProgressPhotoHistoryApiResponse From(ProgressPhotoHistoryResponse history) => new(
        history.Sessions.Select(PhotoCheckInApiResponse.From).ToList(),
        history.TotalSessions,
        history.HasMore);
}

/// <summary>Strict string ↔ enum parsing for progress photo HTTP contracts</summary>
public static class PhotoApiParsing
{
    public static PhotoPose ParsePose(string? rawPose)
    {
        if (string.IsNullOrWhiteSpace(rawPose) || int.TryParse(rawPose, out _))
            throw new InvalidPhotoPoseDomainException();

        if (!Enum.TryParse<PhotoPose>(rawPose.Trim(), ignoreCase: true, out PhotoPose pose) || !Enum.IsDefined(pose))
            throw new InvalidPhotoPoseDomainException();

        return pose;
    }

    public static string FormatPose(PhotoPose pose) => pose switch
    {
        PhotoPose.Front => "front",
        PhotoPose.Side => "side",
        PhotoPose.Back => "back",
        _ => throw new InvalidPhotoPoseDomainException()
    };

    public static bool TryParseVariant(string? rawSize, out PhotoFileVariant variant)
    {
        if (string.Equals(rawSize?.Trim(), "thumb", StringComparison.OrdinalIgnoreCase))
        {
            variant = PhotoFileVariant.Thumb;
            return true;
        }

        if (string.Equals(rawSize?.Trim(), "view", StringComparison.OrdinalIgnoreCase))
        {
            variant = PhotoFileVariant.View;
            return true;
        }

        variant = default;
        return false;
    }
}
