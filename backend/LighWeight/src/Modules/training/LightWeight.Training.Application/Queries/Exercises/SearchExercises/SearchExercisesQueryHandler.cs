using System.Globalization;
using FluentValidation;
using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Utils;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Repositories;

namespace LightWeight.Training.Application.Queries.Exercises.SearchExercises;

/// <summary>Filters in memory: the catalog has a few hundred exercises and is the same for every user</summary>
public sealed class SearchExercisesQueryHandler : IQueryHandler<SearchExercisesQuery, SearchExercisesResponse>
{
    private static readonly CompareInfo Spanish = CultureInfo.GetCultureInfo("es-ES").CompareInfo;

    private readonly IExerciseRepository _exerciseRepository;
    private readonly IValidator<SearchExercisesQuery> _validator;

    public SearchExercisesQueryHandler(IExerciseRepository exerciseRepository, IValidator<SearchExercisesQuery> validator)
    {
        _exerciseRepository = exerciseRepository;
        _validator = validator;
    }

    public async Task<SearchExercisesResponse> HandleAsync(SearchExercisesQuery query, CancellationToken ct = default)
    {
        _validator.ValidateAndThrow(query);
        string[] words = (query.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        MuscleGroups? group = query.MuscleGroup is null ? null : Enum.Parse<MuscleGroups>(query.MuscleGroup, ignoreCase: true);

        List<Exercise> matches = (await _exerciseRepository.GetAllAsync())
            .Where(e => group is null || e.AimMuscleGroups.Contains(group.Value))
            .Where(e => words.All(w => Contains(e.Name, w)))
            .OrderByDescending(e => group is not null && e.PrimaryMuscleGroups.Contains(group.Value))
            .ThenBy(e => e.Name, StringComparer.Create(CultureInfo.GetCultureInfo("es-ES"), ignoreCase: true))
            .ToList();

        return new SearchExercisesResponse
        (
            matches.Count,
            matches.Take(query.Limit).Select(e => new FoundExerciseResponse
            (
                e.Id,
                e.Name,
                e.Laterality.ToString(),
                e.PrimaryMuscleGroups.Select(Converters.MapMuscleGroup).ToList(),
                e.SecondaryMuscleGroups.Select(Converters.MapMuscleGroup).ToList()
            )).ToList()
        );
    }

    private static bool Contains(string name, string word)
        => Spanish.IndexOf(name, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
