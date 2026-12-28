using FluentValidation;
using LightWeight.Training.Application.Queries.Exercises.SearchExercises;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Repositories;
using NSubstitute;

namespace LightWeight.Training.UnitTests.Application;

public class SearchExercisesTests
{
    private readonly IExerciseRepository _exercises = Substitute.For<IExerciseRepository>();

    public SearchExercisesTests()
    {
        _exercises.GetAllAsync().Returns(new List<Exercise>
        {
            Create("Press inclinado con mancuernas", MuscleGroups.Chest, MuscleGroups.Triceps),
            Create("Press banca", MuscleGroups.Chest, MuscleGroups.Triceps),
            Create("Extensión en polea", MuscleGroups.Triceps),
            Create("Curl con mancuernas", MuscleGroups.Biceps)
        });
    }

    private static Exercise Create(string name, MuscleGroups primary, params MuscleGroups[] secondary)
        => Exercise.Create(name, Laterality.Bilateral, new List<MuscleGroups> { primary }, secondary.ToList());

    private Task<SearchExercisesResponse> Search(string? text = null, string? muscleGroup = null, int limit = 20)
        => new SearchExercisesQueryHandler(_exercises, new SearchExercisesQueryValidator())
            .HandleAsync(new SearchExercisesQuery(text, muscleGroup, limit));

    [Theory]
    [InlineData("extension")]
    [InlineData("EXTENSIÓN polea")]
    [InlineData("  polea   extension ")]
    public async Task Search_IgnoresAccentsCaseAndTheOrderOfTheWords(string text)
    {
        SearchExercisesResponse response = await Search(text);
        Assert.Equal("Extensión en polea", Assert.Single(response.Exercises).Name);
    }

    [Fact]
    public async Task Search_ByText_NeedsEveryWord()
    {
        Assert.Equal("Press inclinado con mancuernas", Assert.Single((await Search("press mancuernas")).Exercises).Name);
        Assert.Empty((await Search("press polea")).Exercises);
    }

    [Fact]
    public async Task Search_ByMuscle_PutsFirstTheExercisesThatHaveItAsPrimary()
    {
        SearchExercisesResponse response = await Search(muscleGroup: "triceps");
        Assert.Equal(new[] { "Extensión en polea", "Press banca", "Press inclinado con mancuernas" }, response.Exercises.Select(e => e.Name));
        Assert.Equal(new[] { "Triceps" }, response.Exercises[0].PrimaryMuscleGroups);
        Assert.Equal(new[] { "Triceps" }, response.Exercises[1].SecondaryMuscleGroups);
    }

    [Fact]
    public async Task Search_OverTheLimit_CutsTheListAndSaysHowManyThereAre()
    {
        SearchExercisesResponse response = await Search(limit: 2);
        Assert.Equal(2, response.Exercises.Count);
        Assert.Equal(4, response.TotalMatches);
    }

    [Theory]
    [InlineData("Neck", 20)]
    [InlineData("Chest", 0)]
    [InlineData("Chest", 101)]
    public async Task Search_WithInvalidFilters_Throws(string muscleGroup, int limit)
    {
        await Assert.ThrowsAsync<ValidationException>(() => Search(muscleGroup: muscleGroup, limit: limit));
    }
}
