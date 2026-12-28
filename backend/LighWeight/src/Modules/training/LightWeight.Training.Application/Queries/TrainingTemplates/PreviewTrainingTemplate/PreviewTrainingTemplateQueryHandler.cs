using FluentValidation;
using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Application.TemplatePlans;
using LightWeight.Training.Application.Utils;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Reference;
using LightWeight.Training.Domain.Repositories;

namespace LightWeight.Training.Application.Queries.TrainingTemplates.PreviewTrainingTemplate;

public sealed class PreviewTrainingTemplateQueryHandler : IQueryHandler<PreviewTrainingTemplateQuery, PreviewTrainingTemplateResponse>
{
    private readonly TemplatePlanBuilder _planBuilder;
    private readonly IProgramRepository _programRepository;
    private readonly IExerciseRepository _exerciseRepository;
    private readonly IValidator<PreviewTrainingTemplateQuery> _validator;

    public PreviewTrainingTemplateQueryHandler
    (
        TemplatePlanBuilder planBuilder,
        IProgramRepository programRepository,
        IExerciseRepository exerciseRepository,
        IValidator<PreviewTrainingTemplateQuery> validator
    )
    {
        _planBuilder = planBuilder;
        _programRepository = programRepository;
        _exerciseRepository = exerciseRepository;
        _validator = validator;
    }

    public async Task<PreviewTrainingTemplateResponse> HandleAsync(PreviewTrainingTemplateQuery query, CancellationToken ct = default)
    {
        _validator.ValidateAndThrow(query);
        Program program = await _planBuilder.GetProgramAsync(query.ProgramId, query.UserId);
        TrainingTemplate? baseTemplate = await GetBaseTemplateAsync(query);
        // Never added to the program, so it is not stored
        TrainingTemplate template = await _planBuilder.BuildAsync(query.Plan);

        List<TemplateSet> sets = SetsOf(template);
        List<TemplateSet> baseSets = baseTemplate is null ? new() : SetsOf(baseTemplate);
        Dictionary<Guid, Exercise> exercises = (await _exerciseRepository
            .GetByIdsAsync(sets.Concat(baseSets).Select(s => s.ExerciseId).Distinct().ToList()))
            .ToDictionary(e => e.Id);

        return new PreviewTrainingTemplateResponse
        (
            program.Name,
            template.Name,
            Converters.VolumeLandmarkConverter(template.VolumeLandmark),
            Converters.TrainingDistributionConverter(template.TrainingDistribution),
            template.DurationInDays,
            sets.Count,
            template.TemplateSessions.Select(s => ToResponse(s, exercises)).ToList(),
            CompareVolume(template, baseTemplate, exercises),
            baseTemplate is null ? null : new PreviewBaseTemplateResponse
            (
                baseTemplate.Id,
                baseTemplate.Name,
                Converters.VolumeLandmarkConverter(baseTemplate.VolumeLandmark),
                baseTemplate.DurationInDays,
                baseSets.Count
            )
        );
    }

    /// <summary>A template of another user gives the same error as one that does not exist</summary>
    private async Task<TrainingTemplate?> GetBaseTemplateAsync(PreviewTrainingTemplateQuery query)
    {
        if(query.BaseTrainingTemplateId is not Guid baseId)
        {
            return null;
        }
        Program? program = await _programRepository.GetByTrainingTemplateIdAsync(baseId);
        if(program is null || program.UserId != query.UserId)
        {
            throw new TrainingTemplateNotFoundApplicationException();
        }
        return program.trainingTemplates.SingleOrDefault(t => t.Id == baseId)
            ?? throw new TrainingTemplateNotFoundApplicationException();
    }

    private static List<TemplateSet> SetsOf(TrainingTemplate template)
        => template.TemplateSessions.SelectMany(s => s.TemplateExercises).ToList();

    private static PreviewSessionResponse ToResponse(TemplateSession session, Dictionary<Guid, Exercise> exercises)
        => new
        (
            session.Name,
            session.TemplateExercises.Count,
            session.TemplateExercises
                .GroupBy(s => s.ExerciseId)
                .Select(g => new PreviewExerciseResponse(g.Key, exercises[g.Key].Name, g.Count()))
                .ToList()
        );

    /// <summary>Groups worked by the plan or by the base, so a muscle the plan drops is shown too</summary>
    private static List<PreviewMuscleVolumeResponse> CompareVolume(TrainingTemplate template, TrainingTemplate? baseTemplate, Dictionary<Guid, Exercise> exercises)
    {
        var volume = CountSets(SetsOf(template), exercises);
        var baseVolume = baseTemplate is null ? null : CountSets(SetsOf(baseTemplate), exercises);
        return volume.Keys
            .Union(baseVolume?.Keys ?? Enumerable.Empty<MuscleGroups>())
            .Order()
            .Select(group =>
            {
                var (direct, indirect) = volume.GetValueOrDefault(group);
                var compared = baseVolume?.GetValueOrDefault(group);
                decimal perWeek = PerWeek(direct, template);
                decimal? basePerWeek = compared is null ? null : PerWeek(compared.Value.Direct, baseTemplate!);
                return new PreviewMuscleVolumeResponse
                (
                    Converters.MapMuscleGroup(group),
                    direct,
                    indirect,
                    perWeek,
                    ZoneOf(group, perWeek),
                    compared?.Direct,
                    compared?.Indirect,
                    basePerWeek,
                    basePerWeek is null ? null : ZoneOf(group, basePerWeek.Value)
                );
            })
            .ToList();
    }

    private static string? ZoneOf(MuscleGroups group, decimal weeklyDirectSets)
        => IsraetelVolumeLandmarks.For(group)?.Classify(weeklyDirectSets).ToString();

    private static decimal PerWeek(int sets, TrainingTemplate template)
        => Math.Round(sets * 7m / template.DurationInDays, 1, MidpointRounding.AwayFromZero);

    private static Dictionary<MuscleGroups, (int Direct, int Indirect)> CountSets(List<TemplateSet> sets, Dictionary<Guid, Exercise> exercises)
    {
        var count = new Dictionary<MuscleGroups, (int Direct, int Indirect)>();
        foreach(var set in sets)
        foreach(var group in set.AimMuscleGroups)
        {
            var (direct, indirect) = count.GetValueOrDefault(group);
            count[group] = exercises[set.ExerciseId].PrimaryMuscleGroups.Contains(group)
                ? (direct + 1, indirect)
                : (direct, indirect + 1);
        }
        return count;
    }
}
