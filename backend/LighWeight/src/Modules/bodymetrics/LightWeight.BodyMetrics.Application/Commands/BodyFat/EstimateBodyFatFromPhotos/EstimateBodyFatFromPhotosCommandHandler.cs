using LightWeight.BodyMetrics.Application.AI;
using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Enum;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.EstimateBodyFatFromPhotos;

public sealed class EstimateBodyFatFromPhotosCommandHandler
    : ICommandHandler<EstimateBodyFatFromPhotosCommand, EstimateBodyFatFromPhotosResponse>
{
    private static readonly HashSet<string> AllowedMediaTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    private const int WeightLookupWindowDays = 7;

    private readonly IBodyFatVisionEstimator _estimator;
    private readonly IBodyFatEstimationUsageStore _usageStore;
    private readonly IWeightMeasurementRepository _weights;
    private readonly BodyFatAiOptions _options;
    private readonly IClock _clock;

    public EstimateBodyFatFromPhotosCommandHandler
    (
        IBodyFatVisionEstimator estimator,
        IBodyFatEstimationUsageStore usageStore,
        IWeightMeasurementRepository weights,
        BodyFatAiOptions options,
        IClock clock
    )
    {
        _estimator = estimator;
        _usageStore = usageStore;
        _weights = weights;
        _options = options;
        _clock = clock;
    }

    public async Task<EstimateBodyFatFromPhotosResponse> HandleAsync(EstimateBodyFatFromPhotosCommand command, CancellationToken ct = default)
    {
        if (!_estimator.IsConfigured)
            throw new BodyFatAiDisabledApplicationException();

        ValidateRequest(command);

        DateTime now = _clock.UtcNow;
        DateTime monthStartUtc = new(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        int globalUsed = await _usageStore.CountGlobalConsumedSinceAsync(monthStartUtc, ct);
        if (globalUsed >= Math.Max(0, _options.MonthlyGlobalQuota))
            throw new BodyFatEstimationQuotaExceededApplicationException("El servicio ha alcanzado el límite global de estimaciones con IA de este mes");

        int userUsed = await _usageStore.CountUserConsumedSinceAsync(command.UserId, monthStartUtc, ct);
        int userMonthlyLimit = Math.Max(0, _options.MonthlyUserQuota);
        if (userUsed >= userMonthlyLimit)
            throw new BodyFatEstimationQuotaExceededApplicationException("Has alcanzado tu límite de estimaciones con IA de este mes");

        int hourlyAttempts = await _usageStore.CountUserAttemptsSinceAsync(command.UserId, now.AddHours(-1), ct);
        if (hourlyAttempts >= Math.Max(1, _options.MaxHourlyAttemptsPerUser))
            throw new BodyFatEstimationQuotaExceededApplicationException("Demasiados intentos en la última hora. Inténtalo un poco más tarde");

        decimal? currentWeightKg = await FindNearestWeightAsync(command.UserId, command.CheckInDate, ct);
        PreviousBodyFatContext? previousContext = await BuildPreviousContextAsync(command, ct);

        var estimationRequest = new BodyFatVisionEstimationRequest(
            command.Sex,
            command.CheckInDate,
            currentWeightKg,
            command.CurrentPhotos,
            previousContext);

        BodyFatVisionEstimationResult raw;
        try
        {
            raw = await _estimator.EstimateAsync(estimationRequest, ct);
        }
        catch (BodyFatAiProviderApplicationException)
        {
            // Failed provider calls do not consume the user's monthly quota, but are logged for hourly anti-spam
            await _usageStore.RecordAttemptAsync(new BodyFatEstimationUsageRecord(
                Guid.CreateVersion7(),
                command.UserId,
                now,
                _estimator.ModelName,
                Succeeded: false,
                Estimable: false,
                InputTokens: null,
                OutputTokens: null), ct);
            throw;
        }

        BodyFatVisionEstimationResult normalized = NormalizeAndValidateResult(raw);

        await _usageStore.RecordAttemptAsync(new BodyFatEstimationUsageRecord(
            Guid.CreateVersion7(),
            command.UserId,
            now,
            _estimator.ModelName,
            Succeeded: true,
            Estimable: normalized.Estimable,
            InputTokens: normalized.InputTokens,
            OutputTokens: normalized.OutputTokens), ct);

        int newUsed = normalized.Estimable ? userUsed + 1 : userUsed;
        int remaining = Math.Max(0, userMonthlyLimit - newUsed);

        return new EstimateBodyFatFromPhotosResponse(
            normalized.Estimable,
            normalized.EstimatedPercentage,
            normalized.MinPercentage,
            normalized.MaxPercentage,
            normalized.ReliabilityScore,
            normalized.Explanation,
            normalized.ComparisonNotes,
            normalized.QualityIssues,
            normalized.RejectionReason,
            remaining);
    }

    private void ValidateRequest(EstimateBodyFatFromPhotosCommand command)
    {
        if (!Enum.IsDefined(command.Sex))
            throw new InvalidBodyFatEstimationPhotosApplicationException("El sexo del perfil no es válido");

        if (command.CurrentPhotos is null || command.CurrentPhotos.Count is < 1 or > 3)
            throw new InvalidBodyFatEstimationPhotosApplicationException("Debes enviar entre 1 y 3 fotos del check-in actual");

        ValidatePhotoSet(command.CurrentPhotos, "actual");

        if (command.PreviousPhotos is { Count: > 0 })
        {
            if (command.PreviousPhotos.Count > 3)
                throw new InvalidBodyFatEstimationPhotosApplicationException("Como máximo se pueden enviar 3 fotos del check-in anterior");
            if (command.PreviousCheckInDate is null)
                throw new InvalidBodyFatEstimationPhotosApplicationException("Falta la fecha del check-in anterior");
            ValidatePhotoSet(command.PreviousPhotos, "anterior");
        }
    }

    private void ValidatePhotoSet(List<BodyFatEstimationPhoto> photos, string label)
    {
        var seenPoses = new HashSet<PhotoPose>();
        foreach (BodyFatEstimationPhoto photo in photos)
        {
            if (!Enum.IsDefined(photo.Pose))
                throw new InvalidBodyFatEstimationPhotosApplicationException($"Pose no válida en las fotos del check-in {label}");
            if (!seenPoses.Add(photo.Pose))
                throw new InvalidBodyFatEstimationPhotosApplicationException($"No se pueden repetir poses en el check-in {label}");
            if (photo.Content is null || photo.Content.Length == 0)
                throw new InvalidBodyFatEstimationPhotosApplicationException($"Una de las fotos del check-in {label} está vacía");
            if (photo.Content.Length > _options.MaxImageBytes)
                throw new InvalidBodyFatEstimationPhotosApplicationException($"Una de las fotos del check-in {label} supera el tamaño máximo permitido");
            if (string.IsNullOrWhiteSpace(photo.MediaType) || !AllowedMediaTypes.Contains(photo.MediaType.Trim()))
                throw new InvalidBodyFatEstimationPhotosApplicationException($"Formato de imagen no soportado en el check-in {label} (usa JPEG, PNG o WebP)");
        }
    }

    private async Task<PreviousBodyFatContext?> BuildPreviousContextAsync(EstimateBodyFatFromPhotosCommand command, CancellationToken ct)
    {
        bool hasPhotos = command.PreviousPhotos is { Count: > 0 };
        if (command.PreviousCheckInDate is null || (!hasPhotos && command.PreviousPercentage is null))
            return null;

        decimal? previousWeightKg = await FindNearestWeightAsync(command.UserId, command.PreviousCheckInDate.Value, ct);
        return new PreviousBodyFatContext(
            command.PreviousCheckInDate.Value,
            command.PreviousPercentage,
            previousWeightKg,
            command.PreviousPhotos ?? []);
    }

    private async Task<decimal?> FindNearestWeightAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        DateTime targetUtc = date.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);
        List<WeightMeasurement> candidates = await _weights.GetInDateRangeAsync(
            userId,
            targetUtc.AddDays(-WeightLookupWindowDays),
            targetUtc.AddDays(WeightLookupWindowDays),
            ct);

        if (candidates.Count == 0)
            return null;

        return candidates
            .OrderBy(w => Math.Abs((w.MeasuredAt - targetUtc).Ticks))
            .First()
            .Weight;
    }

    private static BodyFatVisionEstimationResult NormalizeAndValidateResult(BodyFatVisionEstimationResult raw)
    {
        List<string> issues = raw.QualityIssues?
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Take(6)
            .ToList() ?? [];

        if (!raw.Estimable)
        {
            string reason = string.IsNullOrWhiteSpace(raw.RejectionReason)
                ? "Las fotos no permiten realizar una estimación fiable."
                : raw.RejectionReason.Trim();

            return raw with
            {
                EstimatedPercentage = null,
                MinPercentage = null,
                MaxPercentage = null,
                ReliabilityScore = null,
                Explanation = null,
                ComparisonNotes = null,
                QualityIssues = issues,
                RejectionReason = reason
            };
        }

        if (raw.EstimatedPercentage is null)
            throw new BodyFatAiProviderApplicationException("El modelo no devolvió un porcentaje de grasa válido");

        decimal percentage = Math.Round(
            Math.Clamp(raw.EstimatedPercentage.Value, BodyFatMeasurement.MinPercentageValue, BodyFatMeasurement.MaxPercentageValue),
            1,
            MidpointRounding.AwayFromZero);

        decimal? min = null;
        decimal? max = null;
        if (raw.MinPercentage.HasValue && raw.MaxPercentage.HasValue)
        {
            decimal clampedMin = Math.Round(
                Math.Clamp(raw.MinPercentage.Value, BodyFatMeasurement.MinPercentageValue, BodyFatMeasurement.MaxPercentageValue),
                1,
                MidpointRounding.AwayFromZero);
            decimal clampedMax = Math.Round(
                Math.Clamp(raw.MaxPercentage.Value, BodyFatMeasurement.MinPercentageValue, BodyFatMeasurement.MaxPercentageValue),
                1,
                MidpointRounding.AwayFromZero);

            if (clampedMin <= clampedMax)
            {
                min = Math.Min(clampedMin, percentage);
                max = Math.Max(clampedMax, percentage);
            }
        }

        int? reliability = raw.ReliabilityScore.HasValue
            ? Math.Clamp(raw.ReliabilityScore.Value, BodyFatMeasurement.MinReliabilityScore, BodyFatMeasurement.MaxReliabilityScore)
            : null;

        return raw with
        {
            EstimatedPercentage = percentage,
            MinPercentage = min,
            MaxPercentage = max,
            ReliabilityScore = reliability,
            Explanation = string.IsNullOrWhiteSpace(raw.Explanation) ? null : raw.Explanation.Trim(),
            ComparisonNotes = string.IsNullOrWhiteSpace(raw.ComparisonNotes) ? null : raw.ComparisonNotes.Trim(),
            QualityIssues = issues,
            RejectionReason = null
        };
    }
}
