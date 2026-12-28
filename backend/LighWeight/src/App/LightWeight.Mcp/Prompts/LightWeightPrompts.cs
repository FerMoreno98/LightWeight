using System.ComponentModel;
using ModelContextProtocol.Server;

namespace LightWeight.Mcp.Prompts;

[McpServerPromptType]
public sealed class LightWeightPrompts
{
    [McpServerPrompt(Name = "analyze_plateau")]
    [Description("Investigates why an exercise may be stalling by cross-referencing cycle context, strength progression, training load, recovery and nutrition.")]
    public static string AnalyzePlateau(
        [Description("Name (or partial name) of the exercise to investigate, e.g. 'press banca'.")] string exerciseName)
        => $"""
            Please investigate my recent performance on "{exerciseName}" using LightWeight's MCP tools:
            1. Call get_overview to check my active macrocycle stage, mesocycle injuries/notes, body weight trend and recent nutrition.
            2. Call get_strength_progress with search="{exerciseName}" to locate the exerciseId and check whether marks come from different training locations.
            3. Call get_exercise_detail for that exerciseId (paying attention to lowPrecision flags, rep zones, training location and intra-session fatigue).
            4. Call get_training_load and get_training_program to compare planned vs actual weekly muscle volume, RPE, sleep/DOMS/motivation and peri-workout nutrition.

            Summarize what the data actually shows (including any data gaps or caveats), highlight the most plausible factors behind any stall, and suggest concrete options I can adapt to my own training approach.
            """;

    [McpServerPrompt(Name = "review_phase_progress")]
    [Description("Evaluates progress in the current training phase (Bulk, Cut or Maintenance) across weight rate, body composition, nutrition adherence and training load.")]
    public static string ReviewPhaseProgress()
        => """
            Please review my progress in my current training phase using LightWeight's MCP tools:
            1. Call get_overview to inspect my active macrocycle stage, mesocycle status, weekly weight rate and strength highlights.
            2. Call get_body_composition to examine weekly body weight deltas alongside waist/perimeters and skinfolds/body fat %.
            3. Call get_nutrition_history to cross-reference weekly calories (checking daysLogged reliability) and protein (g/kg) against body weight changes.
            4. Call get_training_load and get_training_program to evaluate fatigue, RPE, wellbeing and planned vs actual weekly set volume by muscle group.

            Present an objective read of how body composition, nutrition adherence, performance and recovery align with my current stage, flag any caveats in the data, and outline practical adjustments to consider.
            """;

    [McpServerPrompt(Name = "create_template_variant")]
    [Description("Designs a new training template from an existing one (e.g. raising or lowering its volume) and creates it after the user confirms.")]
    public static string CreateTemplateVariant(
        [Description("What the new template should achieve, e.g. 'una semana MAV priorizando pecho'.")] string goal,
        [Description("Optional name of the template to start from. Without it, the template of the current week is used.")] string? baseTemplateName = null)
        => $"""
            Please design a new training template using LightWeight's MCP tools. Goal: "{goal}". Base: {(string.IsNullOrWhiteSpace(baseTemplateName) ? "the template of my current week" : $"my template \"{baseTemplateName}\", from any of my programs")}.
            1. Call get_training_program to locate the base template and the program the new one belongs to, and get_template_detail to read the base set by set.
            2. Call get_overview and get_training_load to check my phase, injuries, fatigue and how I have been tolerating my current volume.
            3. Call get_volume_landmarks as a starting point, and adjust it with my own history. If you can't tell my training experience, ask me.
            4. Decide the direct weekly sets of each muscle group: which ones go up, which stay and which go down. Prefer keeping my exercises; use search_exercises for any new one.
            5. Call preview_training_template with the base template and fix anything that does not match the goal.
            6. Show me the sessions and the change per muscle group, explain briefly why, and wait for my confirmation.
            7. Only then call create_training_template.
            """;
}
