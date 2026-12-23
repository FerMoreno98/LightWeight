namespace LightWeight.BodyMetrics.Api;

using System.Security.Claims;
using LightWeight.BodyMetrics.Api.DTOs;
using LightWeight.BodyMetrics.Application.Commands.Weights.RegisterWeight;
using LightWeight.BodyMetrics.Application.Commands.Weights.CorrectWeight;
using LightWeight.BodyMetrics.Application.Commands.Weights.DeleteWeight;
using LightWeight.BodyMetrics.Application.Queries.Weights.GetWeightHistory;
using LightWeight.BodyMetrics.Application.Commands.Perimeters.RegisterPerimeters;
using LightWeight.BodyMetrics.Application.Commands.Perimeters.CorrectPerimeters;
using LightWeight.BodyMetrics.Application.Commands.Perimeters.DeletePerimeters;
using LightWeight.BodyMetrics.Application.Queries.Perimeters.GetPerimetersHistory;
using LightWeight.BodyMetrics.Application.Commands.SkinFolds.RegisterSkinFolds;
using LightWeight.BodyMetrics.Application.Commands.SkinFolds.CorrectSkinFolds;
using LightWeight.BodyMetrics.Application.Commands.SkinFolds.DeleteSkinFolds;
using LightWeight.BodyMetrics.Application.Queries.SkinFolds.GetSkinFoldsHistory;
using LightWeight.BodyMetrics.Application.AI;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.RegisterBodyFat;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.CorrectBodyFat;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.DeleteBodyFat;
using LightWeight.BodyMetrics.Application.Commands.BodyFat.EstimateBodyFatFromPhotos;
using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatHistory;
using LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatEstimationQuota;
using LightWeight.BodyMetrics.Application.Commands.Photos.CreatePhotoVault;
using LightWeight.BodyMetrics.Application.Commands.Photos.ChangePhotoVaultPassword;
using LightWeight.BodyMetrics.Application.Commands.Photos.ResetPhotoVault;
using LightWeight.BodyMetrics.Application.Commands.Photos.UploadProgressPhoto;
using LightWeight.BodyMetrics.Application.Commands.Photos.CorrectProgressPhoto;
using LightWeight.BodyMetrics.Application.Commands.Photos.DeleteProgressPhoto;
using LightWeight.BodyMetrics.Application.Queries.Photos;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetPhotoVault;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoHistory;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoCheckIns;
using LightWeight.BodyMetrics.Application.Queries.Photos.GetProgressPhotoFile;
using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.shared.Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

public static class BodyMetricsModule
{
    /// <summary>Max multipart body for uploading one encrypted photo (512 KB thumb + 3 MB view + multipart overhead)</summary>
    private const long MaxPhotoUploadRequestBytes = 4 * 1024 * 1024;
    /// <summary>Max multipart body for AI body fat estimation (up to 6 resized ~768px photos, matching Caddy's 5 MB cap)</summary>
    private const long MaxBodyFatEstimationRequestBytes = 5 * 1024 * 1024;

    public static IEndpointRouteBuilder MapBodyMetricsEndpoints(this IEndpointRouteBuilder app)
    {
        // Every endpoint works on the measurements of the authenticated user
        var group = app.MapGroup("/api/bodymetrics").RequireAuthorization();

        group.MapGet("/weights", GetWeightHistory);
        group.MapPost("/weights", RegisterWeight);
        group.MapPut("/weights/{measurementId:guid}", CorrectWeight);
        group.MapDelete("/weights/{measurementId:guid}", DeleteWeight);
        group.MapGet("/perimeters", GetPerimetersHistory);
        group.MapPost("/perimeters", RegisterPerimeters);
        group.MapPut("/perimeters/{measurementId:guid}", CorrectPerimeters);
        group.MapDelete("/perimeters/{measurementId:guid}", DeletePerimeters);
        group.MapGet("/skinfolds", GetSkinFoldsHistory);
        group.MapPost("/skinfolds", RegisterSkinFolds);
        group.MapPut("/skinfolds/{measurementId:guid}", CorrectSkinFolds);
        group.MapDelete("/skinfolds/{measurementId:guid}", DeleteSkinFolds);
        group.MapGet("/body-fat", GetBodyFatHistory);
        group.MapPost("/body-fat", RegisterBodyFat);
        group.MapPut("/body-fat/{measurementId:guid}", CorrectBodyFat);
        group.MapDelete("/body-fat/{measurementId:guid}", DeleteBodyFat);
        group.MapGet("/body-fat/quota", GetBodyFatEstimationQuota);
        group.MapPost("/body-fat/estimate-from-photos", EstimateBodyFatFromPhotos)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxBodyFatEstimationRequestBytes));

        // Progress photos (E2E encrypted vault + paginated check-ins + comparator index + binary stream)
        group.MapGet("/photos/vault", GetPhotoVault);
        group.MapPost("/photos/vault", CreatePhotoVault);
        group.MapPut("/photos/vault", ChangePhotoVaultPassword);
        group.MapDelete("/photos/vault", ResetPhotoVault);

        group.MapGet("/photos", GetProgressPhotoHistory);
        group.MapGet("/photos/checkins", GetProgressPhotoCheckIns);
        group.MapPost("/photos", UploadProgressPhoto)
            .DisableAntiforgery() // JWT Bearer API endpoint (no browser cookie form auth)
            .WithMetadata(new RequestSizeLimitAttribute(MaxPhotoUploadRequestBytes));
        group.MapGet("/photos/{photoId:guid}/file", GetProgressPhotoFile);
        group.MapPut("/photos/{photoId:guid}", CorrectProgressPhoto);
        group.MapDelete("/photos/{photoId:guid}", DeleteProgressPhoto);

        return app;
    }

    private static Guid UserId(HttpContext httpContext)
    {
        var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? throw new UnauthorizedAccessException();
        return Guid.Parse(userId);
    }

    // ---------------------------------------------------------------- Weights

    private static async Task<IResult> GetWeightHistory(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var history = await mediator.QueryAsync<GetWeightHistoryQuery, List<WeightResponse>>(
            new GetWeightHistoryQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(history);
    }

    private static async Task<IResult> RegisterWeight(WeightRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var id = await mediator.SendAsync<RegisterWeightCommand, Guid>(
            new RegisterWeightCommand(UserId(httpContext), request.Weight, request.MeasuredAt), ct);
        return TypedResults.Ok(new { id });
    }

    private static async Task<IResult> CorrectWeight(Guid measurementId, WeightRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new CorrectWeightCommand(measurementId, UserId(httpContext), request.Weight, request.MeasuredAt), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> DeleteWeight(Guid measurementId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new DeleteWeightCommand(measurementId, UserId(httpContext)), ct);
        return TypedResults.NoContent();
    }

    // ---------------------------------------------------------------- Perimeters

    private static async Task<IResult> GetPerimetersHistory(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var history = await mediator.QueryAsync<GetPerimetersHistoryQuery, List<PerimetersResponse>>(
            new GetPerimetersHistoryQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(history);
    }

    private static async Task<IResult> RegisterPerimeters(PerimetersRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var id = await mediator.SendAsync<RegisterPerimetersCommand, Guid>(
            new RegisterPerimetersCommand(UserId(httpContext), request.ToValues(), request.MeasuredAt), ct);
        return TypedResults.Ok(new { id });
    }

    private static async Task<IResult> CorrectPerimeters(Guid measurementId, PerimetersRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new CorrectPerimetersCommand(measurementId, UserId(httpContext), request.ToValues(), request.MeasuredAt), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> DeletePerimeters(Guid measurementId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new DeletePerimetersCommand(measurementId, UserId(httpContext)), ct);
        return TypedResults.NoContent();
    }

    // ---------------------------------------------------------------- SkinFolds

    private static async Task<IResult> GetSkinFoldsHistory(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var history = await mediator.QueryAsync<GetSkinFoldsHistoryQuery, List<SkinFoldsResponse>>(
            new GetSkinFoldsHistoryQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(history);
    }

    private static async Task<IResult> RegisterSkinFolds(SkinFoldsRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        var id = await mediator.SendAsync<RegisterSkinFoldsCommand, Guid>(
            new RegisterSkinFoldsCommand(UserId(httpContext), request.ToValues(), request.MeasuredAt), ct);
        return TypedResults.Ok(new { id });
    }

    private static async Task<IResult> CorrectSkinFolds(Guid measurementId, SkinFoldsRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new CorrectSkinFoldsCommand(measurementId, UserId(httpContext), request.ToValues(), request.MeasuredAt), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> DeleteSkinFolds(Guid measurementId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new DeleteSkinFoldsCommand(measurementId, UserId(httpContext)), ct);
        return TypedResults.NoContent();
    }

    // ---------------------------------------------------------------- BodyFat

    private static async Task<IResult> GetBodyFatHistory(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        List<BodyFatResponse> history = await mediator.QueryAsync<GetBodyFatHistoryQuery, List<BodyFatResponse>>(
            new GetBodyFatHistoryQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(history.Select(BodyFatApiResponse.From).ToList());
    }

    private static async Task<IResult> RegisterBodyFat(BodyFatRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        BodyFatSource source = BodyFatApiParsing.ParseSource(request.Source);
        Guid id = await mediator.SendAsync<RegisterBodyFatCommand, Guid>(
            new RegisterBodyFatCommand(
                UserId(httpContext),
                request.Percentage,
                source,
                request.MeasuredAt,
                request.MinPercentage,
                request.MaxPercentage,
                request.ReliabilityScore,
                request.Notes), ct);
        return TypedResults.Ok(new { id });
    }

    private static async Task<IResult> CorrectBodyFat(Guid measurementId, BodyFatRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        BodyFatSource source = BodyFatApiParsing.ParseSource(request.Source);
        await mediator.SendAsync(
            new CorrectBodyFatCommand(
                measurementId,
                UserId(httpContext),
                request.Percentage,
                source,
                request.MeasuredAt,
                request.MinPercentage,
                request.MaxPercentage,
                request.ReliabilityScore,
                request.Notes), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> DeleteBodyFat(Guid measurementId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new DeleteBodyFatCommand(measurementId, UserId(httpContext)), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> GetBodyFatEstimationQuota(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        BodyFatEstimationQuotaResponse quota = await mediator.QueryAsync<GetBodyFatEstimationQuotaQuery, BodyFatEstimationQuotaResponse>(
            new GetBodyFatEstimationQuotaQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(quota);
    }

    private static async Task<IResult> EstimateBodyFatFromPhotos(
        [FromForm] string sex,
        [FromForm] DateOnly checkInDate,
        [FromForm] DateOnly? previousCheckInDate,
        [FromForm] decimal? previousPercentage,
        IFormFile? currentFront,
        IFormFile? currentSide,
        IFormFile? currentBack,
        IFormFile? previousFront,
        IFormFile? previousSide,
        IFormFile? previousBack,
        BodyFatAiOptions aiOptions,
        IMediator mediator,
        HttpContext httpContext,
        CancellationToken ct)
    {
        Sex parsedSex = BodyFatApiParsing.ParseSex(sex);

        List<BodyFatEstimationPhoto> currentPhotos = await ReadPhotoSetAsync(
            [(PhotoPose.Front, currentFront), (PhotoPose.Side, currentSide), (PhotoPose.Back, currentBack)],
            aiOptions.MaxImageBytes,
            ct);

        List<BodyFatEstimationPhoto> previousPhotos = await ReadPhotoSetAsync(
            [(PhotoPose.Front, previousFront), (PhotoPose.Side, previousSide), (PhotoPose.Back, previousBack)],
            aiOptions.MaxImageBytes,
            ct);

        EstimateBodyFatFromPhotosResponse result = await mediator.SendAsync<EstimateBodyFatFromPhotosCommand, EstimateBodyFatFromPhotosResponse>(
            new EstimateBodyFatFromPhotosCommand(
                UserId(httpContext),
                parsedSex,
                checkInDate,
                currentPhotos,
                previousCheckInDate,
                previousPercentage,
                previousPhotos.Count > 0 ? previousPhotos : null),
            ct);

        return TypedResults.Ok(result);
    }

    private static async Task<List<BodyFatEstimationPhoto>> ReadPhotoSetAsync(
        (PhotoPose Pose, IFormFile? File)[] files,
        int maxImageBytes,
        CancellationToken ct)
    {
        var photos = new List<BodyFatEstimationPhoto>(3);
        foreach ((PhotoPose pose, IFormFile? file) in files)
        {
            if (file is null) continue;
            if (file.Length <= 0)
                throw new InvalidBodyFatEstimationPhotosApplicationException("Una de las fotos enviadas está vacía");
            if (file.Length > maxImageBytes)
                throw new InvalidBodyFatEstimationPhotosApplicationException("Una de las fotos supera el tamaño máximo permitido");

            await using var ms = new MemoryStream((int)file.Length);
            await file.CopyToAsync(ms, ct);
            photos.Add(new BodyFatEstimationPhoto(pose, ms.ToArray(), file.ContentType ?? string.Empty));
        }

        return photos;
    }

    // ---------------------------------------------------------------- Progress Photos: Vault

    /// <summary>404 while the user has not created their photo vault yet</summary>
    private static async Task<IResult> GetPhotoVault(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        PhotoVaultResponse? vault = await mediator.QueryAsync<GetPhotoVaultQuery, PhotoVaultResponse?>(
            new GetPhotoVaultQuery(UserId(httpContext)), ct);
        return vault is null ? TypedResults.NotFound() : TypedResults.Ok(PhotoVaultApiResponse.From(vault));
    }

    private static async Task<IResult> CreatePhotoVault(PhotoVaultRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        Guid id = await mediator.SendAsync<CreatePhotoVaultCommand, Guid>(
            new CreatePhotoVaultCommand(UserId(httpContext), request.Salt, request.Iterations, request.WrappedKey), ct);
        return TypedResults.Ok(new { id });
    }

    private static async Task<IResult> ChangePhotoVaultPassword(PhotoVaultRequest request, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(
            new ChangePhotoVaultPasswordCommand(UserId(httpContext), request.Salt, request.Iterations, request.WrappedKey), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> ResetPhotoVault(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new ResetPhotoVaultCommand(UserId(httpContext)), ct);
        return TypedResults.NoContent();
    }

    // ---------------------------------------------------------------- Progress Photos: Check-ins & Files

    private static async Task<IResult> GetProgressPhotoHistory(
        [FromQuery] int? skip,
        [FromQuery] int? take,
        IMediator mediator,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var query = new GetProgressPhotoHistoryQuery(
            UserId(httpContext),
            skip ?? 0,
            take ?? GetProgressPhotoHistoryQuery.DefaultPageSize);

        ProgressPhotoHistoryResponse history = await mediator.QueryAsync<GetProgressPhotoHistoryQuery, ProgressPhotoHistoryResponse>(query, ct);
        return TypedResults.Ok(ProgressPhotoHistoryApiResponse.From(history));
    }

    private static async Task<IResult> GetProgressPhotoCheckIns(IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        List<PhotoCheckInResponse> checkIns = await mediator.QueryAsync<GetProgressPhotoCheckInsQuery, List<PhotoCheckInResponse>>(
            new GetProgressPhotoCheckInsQuery(UserId(httpContext)), ct);
        return TypedResults.Ok(checkIns.Select(PhotoCheckInApiResponse.From).ToList());
    }

    private static async Task<IResult> UploadProgressPhoto(
        [FromForm] IFormFile thumb,
        [FromForm] IFormFile view,
        [FromForm] DateTime takenAt,
        [FromForm] string pose,
        IMediator mediator,
        HttpContext httpContext,
        CancellationToken ct)
    {
        PhotoPose parsedPose = PhotoApiParsing.ParsePose(pose);
        int thumbSize = thumb.Length > int.MaxValue ? int.MaxValue : (int)thumb.Length;
        int viewSize = view.Length > int.MaxValue ? int.MaxValue : (int)view.Length;

        await using Stream thumbStream = thumb.OpenReadStream();
        await using Stream viewStream = view.OpenReadStream();

        Guid id = await mediator.SendAsync<UploadProgressPhotoCommand, Guid>(
            new UploadProgressPhotoCommand(UserId(httpContext), takenAt, parsedPose, thumbStream, thumbSize, viewStream, viewSize), ct);

        return TypedResults.Ok(new { id });
    }

    private static async Task<IResult> GetProgressPhotoFile(
        Guid photoId,
        [FromQuery] string? size,
        IMediator mediator,
        HttpContext httpContext,
        CancellationToken ct)
    {
        if (!PhotoApiParsing.TryParseVariant(size, out PhotoFileVariant variant))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "The request is not valid",
                detail: "Query parameter 'size' must be 'thumb' or 'view'");
        }

        ProgressPhotoFileResponse file = await mediator.QueryAsync<GetProgressPhotoFileQuery, ProgressPhotoFileResponse>(
            new GetProgressPhotoFileQuery(photoId, UserId(httpContext), variant), ct);

        httpContext.Response.Headers.CacheControl = "private, no-store";
        return TypedResults.File(file.Content, contentType: "application/octet-stream");
    }

    private static async Task<IResult> CorrectProgressPhoto(
        Guid photoId,
        CorrectProgressPhotoRequest request,
        IMediator mediator,
        HttpContext httpContext,
        CancellationToken ct)
    {
        PhotoPose parsedPose = PhotoApiParsing.ParsePose(request.Pose);
        await mediator.SendAsync(
            new CorrectProgressPhotoCommand(photoId, UserId(httpContext), request.TakenAt, parsedPose), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> DeleteProgressPhoto(Guid photoId, IMediator mediator, HttpContext httpContext, CancellationToken ct)
    {
        await mediator.SendAsync(new DeleteProgressPhotoCommand(photoId, UserId(httpContext)), ct);
        return TypedResults.NoContent();
    }
}
