namespace LightWeight.BodyMetrics.Application.AI;

/// <summary>Configuration for visual body fat estimation (bound from section "BodyFatAi")</summary>
public sealed class BodyFatAiOptions
{
    public const string SectionName = "BodyFatAi";

    public string? ApiKey { get; set; }
    public string Model { get; set; } = "claude-sonnet-5-6";
    public string BaseUrl { get; set; } = "https://api.anthropic.com";
    public string AnthropicVersion { get; set; } = "2023-06-01";
    /// <summary>Upper bound on output tokens (includes adaptive thinking + final JSON)</summary>
    public int MaxTokens { get; set; } = 2048;
    public int TimeoutSeconds { get; set; } = 60;
    public int MonthlyUserQuota { get; set; } = 2;
    public int MonthlyGlobalQuota { get; set; } = 200;
    /// <summary>Soft anti-spam cap on total attempts per user per hour (even rejected/failed ones)</summary>
    public int MaxHourlyAttemptsPerUser { get; set; } = 6;
    /// <summary>Max bytes per resized photo received from the browser</summary>
    public int MaxImageBytes { get; set; } = 1_500_000;

    public bool IsEnabled => !string.IsNullOrWhiteSpace(ApiKey);
}
