using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace LightWeight.Mcp;

/// <summary>
/// Resolves the authenticated user ID exclusively from <see cref="HttpContext.User"/>.
/// MCP tools never accept a user ID as an argument, enforcing strict per-user data isolation.
/// </summary>
public sealed class CurrentMcpUser
{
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
}
