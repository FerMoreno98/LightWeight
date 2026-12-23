namespace LightWeight.BodyMetrics.Infrastructure.AI;

/// <summary>Persistence row tracking each visual body fat estimation attempt for quota and cost audit</summary>
public sealed class BodyFatEstimationUsageEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateTime RequestedAtUtc { get; set; }
    public string Model { get; set; } = string.Empty;
    public bool Succeeded { get; set; }
    public bool Estimable { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
}
