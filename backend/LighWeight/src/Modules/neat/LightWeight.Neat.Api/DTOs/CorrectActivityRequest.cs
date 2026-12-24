namespace LightWeight.Neat.Api.DTOs;

/// <param name="Date">Calendar day of the user, YYYY-MM-DD</param>
public sealed record CorrectActivityRequest(DateOnly Date, int Times, int CaloriesPerTime);
