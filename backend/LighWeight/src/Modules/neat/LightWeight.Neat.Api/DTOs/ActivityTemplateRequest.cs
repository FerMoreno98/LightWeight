namespace LightWeight.Neat.Api.DTOs;

/// <summary>Values of an activity, to create or update it. Minutes and description are optional</summary>
public sealed record ActivityTemplateRequest(string Name, int CaloriesPerTime, int? MinutesPerTime, string? Description);
