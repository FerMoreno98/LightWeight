using LightWeight.Dashboard.Application.Calculations;
using LightWeight.Dashboard.Application.Projections.BodyMetrics;
using LightWeight.Dashboard.Application.Projections.UserProfile;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetBodyFatEvolution;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetPerimetersEvolution;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetSkinFoldsEvolution;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpBodyComposition;

public sealed class GetMcpBodyCompositionQueryHandler : IQueryHandler<GetMcpBodyCompositionQuery, McpBodyCompositionResponse>
{
    public const int MinWeeks = 1;
    public const int MaxWeeks = 52;

    private readonly IBodyMetricsProjectionStore _bodyMetrics;
    private readonly IUserProfileProjectionStore _profiles;
    private readonly IClock _clock;

    public GetMcpBodyCompositionQueryHandler
    (
        IBodyMetricsProjectionStore bodyMetrics,
        IUserProfileProjectionStore profiles,
        IClock clock
    )
    {
        _bodyMetrics = bodyMetrics;
        _profiles = profiles;
        _clock = clock;
    }

    public async Task<McpBodyCompositionResponse> HandleAsync(GetMcpBodyCompositionQuery query, CancellationToken ct = default)
    {
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        int weeks = Math.Clamp(query.Weeks, MinWeeks, MaxWeeks);
        DateTime cutoffUtc = _clock.UtcNow.AddDays(-weeks * 7);
        DateTime cutoffWeekStartUtc = WeeklyAverages.WeekStartOf(cutoffUtc);

        List<WeightProjection> weights = await _bodyMetrics.GetWeightsAsync(query.UserId, ct);
        List<PerimetersProjection> perimeters = await _bodyMetrics.GetPerimetersAsync(query.UserId, ct);
        List<SkinFoldsProjection> skinFolds = await _bodyMetrics.GetSkinFoldsAsync(query.UserId, ct);
        List<BodyFatProjection> bodyFat = await _bodyMetrics.GetBodyFatAsync(query.UserId, ct);
        string? sex = await _profiles.GetSexAsync(query.UserId, ct);

        List<WeeklyAverage> allWeeklyWeights = WeeklyAverages.Calculate(weights.Select(w => (w.MeasuredAt, w.Weight)));
        var weeklyPoints = new List<McpWeeklyWeightPoint>();
        for (int i = 0; i < allWeeklyWeights.Count; i++)
        {
            WeeklyAverage current = allWeeklyWeights[i];
            if (current.WeekStart < cutoffWeekStartUtc)
                continue;
            decimal? delta = i > 0
                ? Math.Round(current.Average - allWeeklyWeights[i - 1].Average, 2, MidpointRounding.AwayFromZero)
                : null;
            weeklyPoints.Add(new McpWeeklyWeightPoint(
                DateOnly.FromDateTime(current.WeekStart),
                current.Average,
                current.Count,
                delta));
        }

        List<PerimetersPoint> windowPerimeters = perimeters
            .Where(p => p.MeasuredAt >= cutoffUtc)
            .Select(p => new PerimetersPoint
            (
                p.MeasuredAt,
                p.Neck,
                p.RightArmRelaxed,
                p.RightArmTensioned,
                p.LeftArmRelaxed,
                p.LeftArmTensioned,
                p.Chest,
                p.Shoulder,
                p.Waist,
                p.Hip,
                p.Abs,
                p.RightThigh,
                p.LeftThigh,
                p.RightCalf,
                p.LeftCalf
            ))
            .ToList();

        List<SkinFoldsPoint> windowSkinFolds = skinFolds
            .Where(s => s.MeasuredAt >= cutoffUtc)
            .Select(s => new SkinFoldsPoint
            (
                s.MeasuredAt,
                s.Abdominal,
                s.Suprailiac,
                s.Tricipital,
                s.Subscapular,
                s.Thigh,
                s.Calf,
                s.Summatory,
                BodyFat.EstimatePercentage(s.Summatory, sex)
            ))
            .ToList();

        List<BodyFatPoint> windowBodyFat = bodyFat
            .Where(b => b.MeasuredAt >= cutoffUtc)
            .Select(b => new BodyFatPoint
            (
                b.MeasuredAt,
                b.Percentage,
                b.Source,
                b.MinPercentage,
                b.MaxPercentage,
                b.ReliabilityScore,
                b.Notes
            ))
            .ToList();

        return new McpBodyCompositionResponse(weeks, weeklyPoints, windowPerimeters, windowSkinFolds, windowBodyFat);
    }
}
