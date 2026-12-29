using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Application.Utils;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.ValueObjects;

namespace LightWeight.Training.Application.TemplatePlans;

/// <summary>
/// Turns an already validated <see cref="TemplatePlan"/> into a template, checking what needs the database.
/// It saves nothing: creating adds the result to the program and previewing only reads it
/// </summary>
public sealed class TemplatePlanBuilder
{
    private readonly IProgramRepository _programRepository;
    private readonly IExerciseRepository _exerciseRepository;

    public TemplatePlanBuilder(IProgramRepository programRepository, IExerciseRepository exerciseRepository)
    {
        _programRepository = programRepository;
        _exerciseRepository = exerciseRepository;
    }

    /// <summary>
    /// Program that will receive the template. A program of another user gives the same error as one that
    /// does not exist, so its existence is not revealed
    /// </summary>
    public async Task<Program> GetProgramAsync(Guid programId, Guid userId)
    {
        Program? program = await _programRepository.GetByIdAsync(programId);
        if(program is not null && program.UserId == userId)
        {
            return program;
        }
        List<Program> userPrograms = await _programRepository.GetAllProgramsOfAUserAsync(userId);
        if(userPrograms.Count == 0)
        {
            throw new UserWithoutProgramsApplicationException();
        }
        throw new ProgramNotFoundApplicationException();
    }

    public async Task<TrainingTemplate> BuildAsync(TemplatePlan plan)
    {
        List<Guid> exerciseIds = plan.Sessions.SelectMany(s => s.Exercises).Select(e => e.ExerciseId).Distinct().ToList();
        Dictionary<Guid, Exercise> exercises = (await _exerciseRepository.GetByIdsAsync(exerciseIds)).ToDictionary(e => e.Id);
        List<Guid> missing = exerciseIds.Where(id => !exercises.ContainsKey(id)).ToList();
        if(missing.Count > 0)
        {
            throw new PlannedExercisesNotFoundApplicationException(missing);
        }

        TrainingTemplate template = TrainingTemplate.Create
        (
            plan.Name,
            Enum.Parse<VolumeLandmarks>(plan.VolumeLandmark, ignoreCase: true),
            Enum.Parse<TrainingDistribution>(plan.TrainingDistribution, ignoreCase: true),
            plan.DurationInDays
        );
        foreach(var session in plan.Sessions)
        {
            template.AddSessionTemplate(BuildSession(session, exercises));
        }
        return template;
    }

    internal static TemplateSession BuildSession(TemplatePlanSession plan, Dictionary<Guid, Exercise> exercises)
    {
        TemplateSession session = TemplateSession.Create(plan.Name);
        var superSets = new Dictionary<string, List<Guid>>(StringComparer.OrdinalIgnoreCase);
        foreach(var planned in plan.Exercises)
        {
            foreach(var set in BuildSets(planned, exercises[planned.ExerciseId]))
            {
                session.AddSet(set);
                if(planned.SuperSetLabel is string label)
                {
                    if(!superSets.TryGetValue(label, out var setIds))
                    {
                        superSets[label] = setIds = new();
                    }
                    setIds.Add(set.Id);
                }
            }
        }
        // The session assigns the group ids and checks each superset covers at least two exercises
        foreach(var setIds in superSets.Values)
        {
            session.CreateSuperSet(setIds);
        }
        return session;
    }

    /// <summary>The planned sets of an entry, without its superset: the session assigns it</summary>
    internal static List<TemplateSet> BuildSets(TemplatePlanExercise planned, Exercise exercise)
    {
        List<MuscleGroups> aimMuscleGroups = ResolveMuscleGroups(planned.AimMuscleGroups, exercise);
        return Enumerable.Range(0, planned.Series)
            .Select(_ => TemplateSet.Create
            (
                planned.ExerciseId,
                RepetitionRange.Create(planned.MaxReps, planned.MinReps),
                planned.ExpectedRPE,
                // Each set owns its list: it is mutable
                aimMuscleGroups.ToList(),
                BuildTechnique(planned.Technique)
            ))
            .ToList();
    }

    /// <summary>Null or empty gives the primary groups of the exercise</summary>
    internal static List<MuscleGroups> ResolveMuscleGroups(List<string>? aimMuscleGroups, Exercise exercise)
    {
        if(aimMuscleGroups is null || aimMuscleGroups.Count == 0)
        {
            return exercise.PrimaryMuscleGroups.ToList();
        }
        List<MuscleGroups> groups = aimMuscleGroups
            .Select(g => Enum.Parse<MuscleGroups>(g, ignoreCase: true))
            .Distinct()
            .ToList();
        // Otherwise the volume per muscle would count work the exercise does not do
        if(groups.Any(g => !exercise.AimMuscleGroups.Contains(g)))
        {
            throw new MuscleGroupNotWorkedByExerciseApplicationException
            (
                exercise.Name,
                exercise.AimMuscleGroups.Select(Converters.MapMuscleGroup)
            );
        }
        return groups;
    }

    internal static AdvanceTrainingTechniques BuildTechnique(string? technique)
    {
        if(technique is null)
        {
            return AdvanceTrainingTechniques.None;
        }
        var parsed = Enum.Parse<TemplatePlanTechnique>(technique, ignoreCase: true);
        return AdvanceTrainingTechniques.Create
        (
            isDropSet: parsed == TemplatePlanTechnique.DropSet,
            isCluster: parsed == TemplatePlanTechnique.Cluster,
            isMyoRep: parsed == TemplatePlanTechnique.MyoRep,
            isRestPause: parsed == TemplatePlanTechnique.RestPause
        );
    }
}
