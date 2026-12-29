using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;

namespace LightWeight.Auth.Tests.Domain;

public class McpScopesTests
{
    private static readonly DateTime Now = new(2026, 12, 28, 10, 0, 0, DateTimeKind.Utc);
    private static readonly string Challenge = new('a', 43);

    private static PersonalAccessToken CreateToken(params string[] scopes)
        => PersonalAccessToken.Create(Guid.CreateVersion7(), "Claude Code", "lw_pat_abcd", "HASH", scopes, Now, null, 0);

    private static OAuthAuthorizationCode IssueCode(params string[] scopes)
        => OAuthAuthorizationCode.Issue("HASH", "client", Guid.CreateVersion7(), "https://claude.ai/cb", Challenge, "https://x.com/api/mcp", scopes, Now);

    [Fact]
    public void TokenAndCode_AcceptWritingTogetherWithReading()
    {
        Assert.Equal(["mcp:read", "training:write"], CreateToken("training:write", "mcp:read").GetScopes());
        Assert.Equal(["mcp:read", "training:write"], IssueCode("training:write", "mcp:read").GetScopes());
    }

    [Fact]
    public void TokenAndCode_RejectWritingWithoutReading()
    {
        Assert.Throws<PersonalAccessTokenScopeInvalidException>(() => CreateToken("training:write"));
        Assert.Equal("invalid_scope", Assert.Throws<OAuthProtocolException>(() => IssueCode("training:write")).ErrorCode);
    }

    [Fact]
    public void TokenAndCode_RejectUnknownScopes()
    {
        Assert.Throws<PersonalAccessTokenScopeInvalidException>(() => CreateToken("mcp:read", "nutrition:write"));
        Assert.Throws<OAuthProtocolException>(() => IssueCode("mcp:read", "nutrition:write"));
    }

    [Fact]
    public void RefreshToken_FollowsTheSameRules()
    {
        static OAuthRefreshToken Create(params string[] scopes)
            => OAuthRefreshToken.CreateInitial(Guid.CreateVersion7(), "HASH", "client", "Claude", Guid.CreateVersion7(), scopes, "https://x.com/api/mcp", Now);

        Assert.Equal(["mcp:read", "training:write"], Create("training:write", "mcp:read").GetScopes());
        Assert.Equal("invalid_scope", Assert.Throws<OAuthProtocolException>(() => Create("training:write")).ErrorCode);
        Assert.Throws<OAuthProtocolException>(() => Create("mcp:read", "nutrition:write"));
        Assert.Throws<OAuthProtocolException>(() => Create());
    }
}
