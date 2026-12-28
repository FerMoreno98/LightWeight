using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol;

namespace LightWeight.Mcp;

/// <summary>
/// Resolves the authenticated user ID exclusively from <see cref="HttpContext.User"/>.
/// MCP tools never accept a user ID as an argument, enforcing strict per-user data isolation.
/// </summary>
public sealed class CurrentMcpUser
{
    /// <summary>Same value as McpScopes.TrainingWrite of the Auth module, which this project does not reference</summary>
    private const string TrainingWriteScope = "training:write";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentMcpUser(IHttpContextAccessor httpContextAccessor)
        => _httpContextAccessor = httpContextAccessor;

    public Guid GetUserId()
    {
        string? rawId = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawId, out Guid userId) || userId == Guid.Empty)
            throw new UnauthorizedAccessException("Authenticated MCP user is missing");
        return userId;
    }

    /// <summary>
    /// User of a tool that changes the training planning. The endpoint only requires reading, so every tool that writes
    /// must get its user from here. The message reaches the AI, so it can tell the user how to fix it
    /// </summary>
    public Guid GetUserIdForTrainingWrite()
    {
        Guid userId = GetUserId();
        if (_httpContextAccessor.HttpContext?.User.HasClaim("scope", TrainingWriteScope) != true)
            throw new McpException(
                "This connection is read-only. To allow changes, the user has to reconnect LightWeight and enable the training edit " +
                "permission in the consent screen, or create a new personal token with that permission in their profile.");
        return userId;
    }
}
