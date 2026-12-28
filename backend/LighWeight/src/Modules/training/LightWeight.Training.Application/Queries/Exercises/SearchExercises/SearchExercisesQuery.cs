using LightWeight.shared.Mediator;

namespace LightWeight.Training.Application.Queries.Exercises.SearchExercises;

/// <summary>Exercises of the catalog that match every filter given</summary>
/// <param name="Text">Words the name must contain, in any order and ignoring case and accents</param>
/// <param name="MuscleGroup">Group the exercise works, as primary or secondary</param>
public sealed record SearchExercisesQuery(string? Text = null, string? MuscleGroup = null, int Limit = 20) : IQuery<SearchExercisesResponse>;

/// <param name="TotalMatches">Matches before applying the limit</param>
public sealed record SearchExercisesResponse(int TotalMatches, IReadOnlyList<FoundExerciseResponse> Exercises);

public sealed record FoundExerciseResponse
(
    Guid Id,
    string Name,
    string Laterality,
    IReadOnlyList<string> PrimaryMuscleGroups,
    IReadOnlyList<string> SecondaryMuscleGroups
);
