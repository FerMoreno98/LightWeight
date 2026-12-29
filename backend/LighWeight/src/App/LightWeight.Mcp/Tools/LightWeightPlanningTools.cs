using System.ComponentModel;
using System.Text.Json;
using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Commands.Programs.CreateProgram;
using LightWeight.Training.Application.Commands.TrainingTemplates.CreateFullTrainingTemplate;
using LightWeight.Training.Application.Commands.TrainingTemplates.DeleteTrainingTemplate;
using LightWeight.Training.Application.Commands.TrainingTemplates.UpdateFullTrainingTemplate;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Application.Queries.Exercises.SearchExercises;
using LightWeight.Training.Application.Queries.TrainingTemplates.PreviewTrainingTemplate;
using ModelContextProtocol.Server;

namespace LightWeight.Mcp.Tools;

/// <summary>
/// Tools to plan training. The ones that write take the user from <see cref="CurrentMcpUser.GetUserIdForTrainingWrite"/>,
/// because the endpoint only requires the reading scope
/// </summary>
[McpServerToolType]
public sealed class LightWeightPlanningTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IMediator _mediator;
    private readonly CurrentMcpUser _currentUser;

    public LightWeightPlanningTools(IMediator mediator, CurrentMcpUser currentUser)
    {
        _mediator = mediator;
        _currentUser = currentUser;
    }

    [McpServerTool(Name = "search_exercises", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Searches the exercise catalog (names in Spanish) and returns the exerciseId needed to plan a template, with the primary and secondary muscle " +
        "groups of each exercise. With a muscle group, the exercises that have it as primary come first. totalMatches tells whether the list was cut. " +
        "The catalog does not know what equipment the user has or which exercises suit them: check their history or ask.")]
    public async Task<string> SearchExercisesAsync(
        [Description("Optional words the name must contain, in Spanish and in any order (e.g. 'press inclinado mancuernas').")] string? text = null,
        [Description("Optional muscle group: Chest, Back, Traps, FrontDelts, SideDelts, RearDelts, Triceps, Biceps, Forearms, Abs, Glutes, Quads, Hamstring, Calves or Adductors.")] string? muscleGroup = null,
        [Description("Maximum number of exercises returned (default 20, 1..100).")] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        SearchExercisesResponse result = await _mediator
            .QueryAsync<SearchExercisesQuery, SearchExercisesResponse>(
                new SearchExercisesQuery(text, OptionalInput.Normalize(muscleGroup), limit), cancellationToken);

        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "preview_training_template", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Checks a complete template and returns its volume per muscle group WITHOUT saving anything. Always call it before create_training_template and " +
        "show the user the result. directSets only count exercises that have the muscle as primary; indirectSets are sets aimed at the muscle with " +
        "exercises that work it as secondary, so they are 0 when aimMuscleGroups is omitted even if the exercise also works it. " +
        "zone places directSetsPerWeek in the volume landmarks for a muscle that is NOT prioritized (BelowMV, MV, MEV, MAV, MRV, AboveMRV; null without " +
        "published landmarks): if the user prioritizes a muscle and reduces the others, compare it with priorityMAV/priorityMRV of get_volume_landmarks " +
        "instead. With baseTrainingTemplateId it also returns the base volume and the differences (use the weekly one if they last different days), including muscles the new template drops. " +
        "If the muscles the user prioritizes do not reach the zone of the volumeLandmark label, tell them, and propose more volume or another label. " +
        "Justify big jumps over the base (e.g. a muscle going up more than about a third), especially when the RPE goes up too, or propose a smaller step.")]
    public async Task<string> PreviewTrainingTemplateAsync(
        [Description("Program ID (GUID) the template would be added to, from get_training_program.")] Guid programId,
        [Description("The complete template.")] TemplateInput template,
        [Description("Optional ID (GUID) of the template it is based on, from any program of the user, to compare the volume.")] Guid? baseTrainingTemplateId = null,
        CancellationToken cancellationToken = default)
    {
        PreviewTrainingTemplateResponse result = await _mediator
            .QueryAsync<PreviewTrainingTemplateQuery, PreviewTrainingTemplateResponse>(
                new PreviewTrainingTemplateQuery(programId, _currentUser.GetUserId(), template?.ToPlan()!, baseTrainingTemplateId), cancellationToken);

        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "create_training_template", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description(
        "Creates a new template with all its sessions and sets at the end of a program. It never changes existing templates or the current week. " +
        "Only call it after preview_training_template and once the user has confirmed that template. Send the complete template, not the changes over the base. " +
        "The weeks of a mesocycle can only use templates of its program: for a variant of the current block use the program of the active mesocycle " +
        "(get_training_program without programId), and ask the user if it is not clear which program they want. If the user has no programs, propose one " +
        "and use create_program. Calling it twice creates two templates. Requires the training edit permission.")]
    public async Task<string> CreateTrainingTemplateAsync(
        [Description("Program ID (GUID) the template is added to, from get_training_program.")] Guid programId,
        [Description("The complete template, exactly as previewed.")] TemplateInput template,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserIdForTrainingWrite();
        Guid templateId = await _mediator
            .SendAsync<CreateFullTrainingTemplateCommand, Guid>(
                new CreateFullTrainingTemplateCommand(programId, userId, template?.ToPlan()!), cancellationToken);

        return JsonSerializer.Serialize(new { TrainingTemplateId = templateId, ProgramId = programId }, JsonOptions);
    }

    [McpServerTool(Name = "update_training_template", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description(
        "Edits an existing template: adds, changes, removes and reorders sets and sessions, renames it or changes its landmark label. All the changes " +
        "of a call are saved, or none if one fails. Send only what changes: the rest stays as it is. First call get_template_detail to get the IDs, " +
        "explain the user exactly what will change (including the sets per muscle group) and wait for their confirmation; warn them if it is the " +
        "template of the current week, because the sessions they have left will change. Performed sessions are never modified. Prefer changing sets " +
        "over removing and adding them again, so they keep their link with what was trained. To try a different volume without losing the current " +
        "plan, create a new template instead. Afterwards the IDs of new sets come from get_template_detail. Requires the training edit permission.")]
    public async Task<string> UpdateTrainingTemplateAsync(
        [Description("ID (GUID) of the template to edit, from get_training_program.")] Guid trainingTemplateId,
        [Description("What to change. Omit every field that does not change.")] TemplateChangesInput changes,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserIdForTrainingWrite();
        await _mediator.SendAsync(
            new UpdateFullTrainingTemplateCommand(trainingTemplateId, userId, changes?.ToChanges()!), cancellationToken);

        return JsonSerializer.Serialize(new { TrainingTemplateId = trainingTemplateId, Updated = true }, JsonOptions);
    }

    [McpServerTool(Name = "delete_training_template", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description(
        "Deletes a template with its sessions and sets. The user cannot restore it from the app; what they already trained with it is kept. " +
        "Only call it when the user asks to delete that specific template and, after you tell them its name and program, confirms it. Never delete one " +
        "on your own initiative, e.g. to replace it or to tidy up. If it is the template of the week in progress, it returns an error without deleting: " +
        "explain the user that they could not start the sessions left this week, and only repeat the call with deleteCurrentWeekTemplate if they " +
        "confirm it again. Requires the training edit permission.")]
    public async Task<string> DeleteTrainingTemplateAsync(
        [Description("ID (GUID) of the template to delete, from get_training_program.")] Guid trainingTemplateId,
        [Description("True only after the user has been warned that it is the template of the week in progress and has confirmed.")] bool deleteCurrentWeekTemplate = false,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserIdForTrainingWrite();
        try
        {
            await _mediator.SendAsync(
                new DeleteTrainingTemplateCommand(trainingTemplateId, userId, deleteCurrentWeekTemplate), cancellationToken);
        }
        catch (UnauthorizedAccessException)
        {
            // Same answer as for a template that does not exist, so nobody learns that the id is of another user
            throw new TrainingTemplateNotFoundApplicationException();
        }

        return JsonSerializer.Serialize(new { TrainingTemplateId = trainingTemplateId, Deleted = true }, JsonOptions);
    }

    [McpServerTool(Name = "create_program", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description(
        "Creates an empty training program; add its templates afterwards with create_training_template. Only call it when the user wants a new program or " +
        "has none, and has confirmed its name, periodization and muscle groups. It does not start any training block: the user does that in the app. " +
        "Requires the training edit permission.")]
    public async Task<string> CreateProgramAsync(
        [Description("Name of the program. Max 200 characters.")] string name,
        [Description("Linear, Ondulating, Block or MikeIsraetel.")] string periodization,
        [Description("Muscle groups the program prioritizes, with the names of search_exercises. It can be empty.")] List<string> aimMuscleGroups,
        CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUser.GetUserIdForTrainingWrite();
        Guid programId = await _mediator
            .SendAsync<CreateProgramCommand, Guid>(
                new CreateProgramCommand(userId, name, periodization, aimMuscleGroups), cancellationToken);

        return JsonSerializer.Serialize(new { ProgramId = programId }, JsonOptions);
    }
}
