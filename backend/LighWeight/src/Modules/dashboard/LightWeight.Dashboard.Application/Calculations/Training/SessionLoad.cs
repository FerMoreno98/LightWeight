using LightWeight.Dashboard.Application.Projections.Training;

namespace LightWeight.Dashboard.Application.Calculations.Training;

/// <param name="TotalSets">Every set performed in the session (planned, extra, body weight and techniques)</param>
/// <param name="AverageRpe">Average RPE of the sets with RPE above zero, rounded to 1 decimal; null when none has RPE</param>
public sealed record SessionLoadPoint(TrainingSessionProjection Session, int TotalSets, decimal? AverageRpe);

/// <summary>
/// Effort and workload of each session: how many sets were performed and their average RPE, ordered from the oldest
/// session. Independent of 1RM estimations, so every session (body weight, techniques, new routines) has a value
/// </summary>
public static class SessionLoad
{
    public static List<SessionLoadPoint> Calculate(IReadOnlyCollection<TrainingSessionProjection> sessions, IReadOnlyCollection<TrainingSetProjection> sets)
    {
        var setsBySession = sets
            .GroupBy(s => s.SessionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return sessions
            .OrderBy(s => s.StartedAt)
            .Select(session =>
            {
                if (!setsBySession.TryGetValue(session.SessionId, out var sessionSets) || sessionSets.Count == 0)
                    return new SessionLoadPoint(session, 0, null);

                var rated = sessionSets.Where(s => s.Rpe > 0).ToList();
                decimal? averageRpe = rated.Count > 0
                    ? Math.Round(rated.Average(s => s.Rpe), 1, MidpointRounding.AwayFromZero)
                    : null;

                return new SessionLoadPoint(session, sessionSets.Count, averageRpe);
            })
            .ToList();
    }
}
