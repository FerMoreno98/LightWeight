using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LightWeight.BodyMetrics.Application.AI;
using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Domain.Enum;
using Microsoft.Extensions.Logging;

namespace LightWeight.BodyMetrics.Infrastructure.AI;

/// <summary>
/// Calls Anthropic Messages API (default: claude-sonnet-5-6) with strict JSON schema structured output
/// to estimate body fat percentage, range, reliability score (0..100), and visual/comparison notes.
/// Images exist only in memory for the duration of the HTTP request and are never persisted or logged
/// </summary>
public sealed class AnthropicBodyFatVisionEstimator : IBodyFatVisionEstimator
{
    private const string SystemPrompt = """
        Eres un evaluador experto en composición corporal visual para seguimiento de fitness.
        Tu tarea es estimar de forma honesta, objetiva y conservadora el porcentaje de grasa corporal (%)
        a partir de fotos de progreso (poses frontal, lateral y/o espalda), devolviendo también un índice de
        fiabilidad (0 a 100) y una explicación breve y clara en español.

        Reglas obligatorias:
        1. Si las fotos no muestran un cuerpo humano evaluable (p. ej. ropa holgada que tapa el torso y cintura,
           imagen demasiado oscura/borrosa, objeto irrelevante o encuadre inutilizable), devuelve estimable=false
           y explica brevemente el motivo en rejectionReason.
        2. Evalúa por zonas visibles (abdomen y cintura/oblicuos, separación hombro-brazo, espalda/zona lumbar,
           piernas si se ven) y ten en cuenta el sexo indicado para la referencia fisiológica.
        3. Si se incluyen fotos y/o datos del check-in anterior, úsalos como ancla para valorar el cambio relativo
           y comprueba explícitamente si las condiciones son comparables (mismo espejo, iluminación, distancia,
           ángulo, postura). Si notas diferencias (p. ej. espejo distinto, luz más cenital o postura diferente),
           indícalo claramente en comparisonNotes y penaliza reliabilityScore.
        4. Rúbrica de reliabilityScore (0..100):
           - Base 90 si hay las 3 poses (frontal, lateral, espalda) con buena luz, nitidez y visibilidad corporal.
           - Resta 15-25 si faltan poses (1 pose: máx. ~60; 2 poses: máx. ~78).
           - Resta 10-25 por iluminación desigual, sombras duras, desenfoque o ropa que oculte cintura/abdomen.
           - Resta 10-20 si el entorno (espejo, luz, encuadre) cambia notablemente respecto al check-in anterior.
           - Nunca superes 90 (una foto 2D siempre tiene incertidumbre intrínseca).
        5. Rango (minPercentage..maxPercentage): refleja la incertidumbre real (±1.5% a ±3.5% según fiabilidad),
           con minPercentage <= estimatedPercentage <= maxPercentage.
        6. Sé conciso, neutral y respetuoso. Todo el texto debe estar en español.
        """;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    // Literal JSON on purpose: JsonOptions uses snake_case, which would turn "additionalProperties" into
    // "additional_properties" and Anthropic rejects the request with a 400. A JsonElement is written as is
    private static readonly JsonElement OutputSchema = JsonDocument.Parse("""
        {
          "type": "object",
          "properties": {
            "estimable": { "type": "boolean" },
            "estimated_percentage": { "type": ["number", "null"] },
            "min_percentage": { "type": ["number", "null"] },
            "max_percentage": { "type": ["number", "null"] },
            "reliability_score": { "type": ["integer", "null"] },
            "explanation": { "type": ["string", "null"] },
            "comparison_notes": { "type": ["string", "null"] },
            "quality_issues": { "type": "array", "items": { "type": "string" } },
            "rejection_reason": { "type": ["string", "null"] }
          },
          "required": [
            "estimable",
            "estimated_percentage",
            "min_percentage",
            "max_percentage",
            "reliability_score",
            "explanation",
            "comparison_notes",
            "quality_issues",
            "rejection_reason"
          ],
          "additionalProperties": false
        }
        """).RootElement.Clone();

    private readonly HttpClient _httpClient;
    private readonly BodyFatAiOptions _options;
    private readonly ILogger<AnthropicBodyFatVisionEstimator> _logger;

    public AnthropicBodyFatVisionEstimator(
        HttpClient httpClient,
        BodyFatAiOptions options,
        ILogger<AnthropicBodyFatVisionEstimator> logger)
    {
        _httpClient = httpClient;
        _options = options;
        _logger = logger;
    }

    public bool IsConfigured => _options.IsEnabled;
    public string ModelName => _options.Model;

    public async Task<BodyFatVisionEstimationResult> EstimateAsync(BodyFatVisionEstimationRequest request, CancellationToken ct = default)
    {
        if (!IsConfigured)
            throw new BodyFatAiDisabledApplicationException();

        var contentBlocks = BuildContentBlocks(request);
        var payload = new
        {
            model = _options.Model,
            max_tokens = Math.Max(512, _options.MaxTokens),
            system = SystemPrompt,
            messages = new[]
            {
                new
                {
                    role = "user",
                    content = contentBlocks
                }
            },
            output_config = new
            {
                // Thinking is billed as output and shares max_tokens with the JSON: low effort keeps it short
                effort = "low",
                format = new
                {
                    type = "json_schema",
                    schema = OutputSchema
                }
            }
        };

        string requestJson = JsonSerializer.Serialize(payload, JsonOptions);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, BuildMessagesUri())
        {
            Content = new StringContent(requestJson, Encoding.UTF8, "application/json")
        };
        httpRequest.Headers.Add("x-api-key", _options.ApiKey);
        httpRequest.Headers.Add("anthropic-version", _options.AnthropicVersion);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(httpRequest, ct);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Anthropic body fat estimation timed out after {TimeoutSeconds}s (model {Model})", _options.TimeoutSeconds, _options.Model);
            throw new BodyFatAiProviderApplicationException("La estimación con IA ha tardado demasiado. Inténtalo de nuevo más tarde.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Anthropic body fat estimation failed with network error (model {Model})", _options.Model);
            throw new BodyFatAiProviderApplicationException("No se pudo conectar con el servicio de IA en este momento.");
        }

        using (response)
        {
            string responseBody = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                // Anthropic's error body is {"type":"error","error":{"type","message"}}: it never echoes the images
                _logger.LogWarning(
                    "Anthropic body fat estimation returned HTTP {StatusCode} (model {Model}): {ErrorType} {ErrorMessage}",
                    (int)response.StatusCode,
                    _options.Model,
                    ReadErrorField(responseBody, "type"),
                    ReadErrorField(responseBody, "message"));

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                    throw new BodyFatAiProviderApplicationException("El proveedor de IA está saturado o alcanzó su límite temporal. Inténtalo más tarde.");

                throw new BodyFatAiProviderApplicationException("No se pudo completar la estimación con IA en este momento.");
            }

            return ParseAnthropicResponse(responseBody);
        }
    }

    private static string? ReadErrorField(string responseBody, string field)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(responseBody);
            return doc.RootElement.TryGetProperty("error", out JsonElement error)
                && error.TryGetProperty(field, out JsonElement value)
                ? value.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private Uri BuildMessagesUri()
    {
        string baseUrl = _options.BaseUrl.TrimEnd('/');
        return new Uri($"{baseUrl}/v1/messages", UriKind.Absolute);
    }

    private static List<object> BuildContentBlocks(BodyFatVisionEstimationRequest request)
    {
        var blocks = new List<object>();

        var contextText = new StringBuilder();
        contextText.AppendLine($"Sexo de referencia: {(request.Sex == Sex.Male ? "Hombre" : "Mujer")}");
        contextText.AppendLine($"Fecha del check-in actual: {request.CheckInDate:yyyy-MM-dd}");
        if (request.CurrentWeightKg.HasValue)
            contextText.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Peso corporal más cercano al check-in actual: {request.CurrentWeightKg.Value:0.0} kg"));
        contextText.AppendLine($"Poses proporcionadas en el check-in actual: {string.Join(", ", request.CurrentPhotos.Select(p => FormatPoseEs(p.Pose)))}");

        if (request.PreviousCheckIn is { } prev)
        {
            contextText.AppendLine();
            contextText.AppendLine($"Contexto del check-in anterior ({prev.Date:yyyy-MM-dd}):");
            if (prev.Percentage.HasValue)
                contextText.AppendLine(string.Create(CultureInfo.InvariantCulture, $"- Estimación/medición anterior de grasa: {prev.Percentage.Value:0.0}%"));
            if (prev.WeightKg.HasValue)
                contextText.AppendLine(string.Create(CultureInfo.InvariantCulture, $"- Peso corporal en check-in anterior: {prev.WeightKg.Value:0.0} kg"));
            if (request.CurrentWeightKg.HasValue && prev.WeightKg.HasValue)
            {
                decimal deltaKg = request.CurrentWeightKg.Value - prev.WeightKg.Value;
                contextText.AppendLine(string.Create(CultureInfo.InvariantCulture, $"- Cambio de peso entre check-ins: {deltaKg:+0.0;-0.0;0.0} kg"));
            }
            if (prev.Photos.Count > 0)
                contextText.AppendLine($"- Se adjuntan también {prev.Photos.Count} foto(s) del check-in anterior para comparar cambios visuales y consistencia de entorno (espejo/luz/ángulo).");
        }

        blocks.Add(new { type = "text", text = contextText.ToString().Trim() });

        if (request.PreviousCheckIn is { Photos.Count: > 0 } prevWithPhotos)
        {
            foreach (BodyFatEstimationPhoto photo in prevWithPhotos.Photos)
            {
                blocks.Add(new { type = "text", text = $"[CHECK-IN ANTERIOR {prevWithPhotos.Date:yyyy-MM-dd} — Pose {FormatPoseEs(photo.Pose)}]" });
                blocks.Add(ToImageBlock(photo));
            }
        }

        foreach (BodyFatEstimationPhoto photo in request.CurrentPhotos)
        {
            blocks.Add(new { type = "text", text = $"[CHECK-IN ACTUAL {request.CheckInDate:yyyy-MM-dd} — Pose {FormatPoseEs(photo.Pose)}]" });
            blocks.Add(ToImageBlock(photo));
        }

        blocks.Add(new { type = "text", text = "Devuelve únicamente el objeto JSON conforme al esquema solicitado." });
        return blocks;
    }

    private static object ToImageBlock(BodyFatEstimationPhoto photo) => new
    {
        type = "image",
        source = new
        {
            type = "base64",
            media_type = photo.MediaType.Trim().ToLowerInvariant(),
            data = Convert.ToBase64String(photo.Content)
        }
    };

    private static string FormatPoseEs(PhotoPose pose) => pose switch
    {
        PhotoPose.Front => "frontal",
        PhotoPose.Side => "lateral",
        PhotoPose.Back => "espalda",
        _ => "desconocida"
    };

    private BodyFatVisionEstimationResult ParseAnthropicResponse(string responseBody)
    {
        try
        {
            using JsonDocument envelope = JsonDocument.Parse(responseBody);
            JsonElement root = envelope.RootElement;

            int? inputTokens = null;
            int? outputTokens = null;
            if (root.TryGetProperty("usage", out JsonElement usage))
            {
                if (usage.TryGetProperty("input_tokens", out JsonElement inTok) && inTok.TryGetInt32(out int inVal))
                    inputTokens = inVal;
                if (usage.TryGetProperty("output_tokens", out JsonElement outTok) && outTok.TryGetInt32(out int outVal))
                    outputTokens = outVal;
            }

            // Only end_turn guarantees JSON that follows the schema (max_tokens truncates it, refusal has none)
            string? stopReason = root.TryGetProperty("stop_reason", out JsonElement stopEl) ? stopEl.GetString() : null;
            if (stopReason != "end_turn")
            {
                _logger.LogWarning(
                    "Anthropic body fat estimation stopped with {StopReason} (model {Model}, tokens {InputTokens}/{OutputTokens})",
                    stopReason,
                    _options.Model,
                    inputTokens,
                    outputTokens);
                throw new BodyFatAiProviderApplicationException("La IA no pudo completar la estimación. Inténtalo de nuevo más tarde.");
            }

            // Claude Sonnet 5.6 uses adaptive thinking, so content may contain thinking blocks before the final text block
            string? textJson = null;
            if (root.TryGetProperty("content", out JsonElement content) && content.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement block in content.EnumerateArray())
                {
                    if (block.TryGetProperty("type", out JsonElement typeEl)
                        && string.Equals(typeEl.GetString(), "text", StringComparison.OrdinalIgnoreCase)
                        && block.TryGetProperty("text", out JsonElement textEl))
                    {
                        textJson = textEl.GetString();
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(textJson))
                throw new BodyFatAiProviderApplicationException("La respuesta del modelo de IA llegó vacía.");

            AnthropicStructuredOutput? parsed = JsonSerializer.Deserialize<AnthropicStructuredOutput>(textJson, JsonOptions);
            if (parsed is null)
                throw new BodyFatAiProviderApplicationException("No se pudo interpretar la respuesta del modelo de IA.");

            _logger.LogInformation(
                "Anthropic body fat estimation completed (model {Model}, estimable {Estimable}, tokens {InputTokens}/{OutputTokens})",
                _options.Model,
                parsed.Estimable,
                inputTokens,
                outputTokens);

            return new BodyFatVisionEstimationResult(
                parsed.Estimable,
                parsed.EstimatedPercentage,
                parsed.MinPercentage,
                parsed.MaxPercentage,
                parsed.ReliabilityScore,
                parsed.Explanation,
                parsed.ComparisonNotes,
                parsed.QualityIssues ?? [],
                parsed.RejectionReason,
                inputTokens,
                outputTokens);
        }
        catch (BodyFatAiProviderApplicationException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse Anthropic structured output JSON (model {Model})", _options.Model);
            throw new BodyFatAiProviderApplicationException("La respuesta del modelo de IA no tuvo el formato esperado.");
        }
    }

    private sealed record AnthropicStructuredOutput(
        bool Estimable,
        decimal? EstimatedPercentage,
        decimal? MinPercentage,
        decimal? MaxPercentage,
        int? ReliabilityScore,
        string? Explanation,
        string? ComparisonNotes,
        List<string>? QualityIssues,
        string? RejectionReason);
}
