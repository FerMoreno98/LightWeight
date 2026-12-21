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
}
