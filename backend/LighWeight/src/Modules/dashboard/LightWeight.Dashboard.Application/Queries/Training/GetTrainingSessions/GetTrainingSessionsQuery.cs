using LightWeight.Dashboard.Application.Calculations.Nutrition;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Training.GetTrainingSessions;

/// <summary>Every session of the user, from the oldest, with its workload (sets and average RPE), wellbeing and nutrition</summary>
/// <param name="MacrocycleId">Only the sessions of this macrocycle (null: the whole history)</param>
public sealed record GetTrainingSessionsQuery(Guid UserId, Guid? MacrocycleId = null) : IQuery<List<TrainingSessionSummaryResponse>>;

/// <param name="TotalSets">Total sets performed in the session</param>
/// <param name="AverageRpe">Average RPE of the sets with RPE above zero; null when none has RPE</param>
/// <param name="Nutrition">What the user ate around the session (FatSecret diary); null without diary around it</param>
public sealed record TrainingSessionSummaryResponse
(
    Guid SessionId,
    string Name,
    int WeekNumber,
    DateTime StartedAt,
    int TotalSets,
    decimal? AverageRpe,
    int Motivation,
    int Sleep,
    int Doms,
    SessionNutrition? Nutrition,
    Guid? LocationId = null,
    string? LocationName = null
);
