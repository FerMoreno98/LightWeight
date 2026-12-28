namespace LightWeight.Auth.Api.DTOs;

public sealed record CreatePersonalAccessTokenRequest(string Name, DateTime? ExpiresAt = null, bool AllowTrainingWrite = false);
