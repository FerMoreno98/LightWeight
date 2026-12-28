namespace LightWeight.Auth.Domain.Aggregates;

/// <summary>
/// Scopes the credentials of an MCP client can have. Single source of truth for personal access tokens and OAuth.
/// Reading is the base of every credential: the MCP endpoint requires it, so writing alone would be useless
/// </summary>
public static class McpScopes
{
    public const string Read = "mcp:read";
    /// <summary>Create, edit and delete the training planning (programs and templates), never what was performed</summary>
    public const string TrainingWrite = "training:write";

    /// <summary>Every supported scope, the ones the server advertises</summary>
    public static IReadOnlyList<string> All { get; } = [Read, TrainingWrite];

    public static bool IsSupported(string scope) => All.Contains(scope, StringComparer.Ordinal);

    /// <summary>Whether a credential can be issued with exactly these scopes</summary>
    public static bool AreGrantable(IReadOnlyCollection<string>? scopes)
        => scopes is not null && scopes.Contains(Read, StringComparer.Ordinal) && scopes.All(IsSupported);
}
