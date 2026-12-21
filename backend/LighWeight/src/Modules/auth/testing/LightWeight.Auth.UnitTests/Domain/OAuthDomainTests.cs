using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;

namespace LightWeight.Auth.Tests.Domain;

public class OAuthDomainTests
{
    private static readonly DateTime Now = new(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.CreateVersion7();
    private const string ValidChallenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";
    private const string ValidHash = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";
    private const string Resource = "https://lightweight.example.com/api/mcp";

    // ─── OAuthClient ─────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("https://claude.ai/api/mcp/auth_callback", true)]
    [InlineData("https://claude.com/api/mcp/auth_callback", true)]
    [InlineData("https://chatgpt.com/connector_platform_oauth_redirect", true)]
    [InlineData("http://localhost:6274/oauth/callback", true)]
    [InlineData("http://127.0.0.1:8080/callback", true)]
    [InlineData("http://evil.example.com/callback", false)]
    [InlineData("https://claude.ai/callback#fragment", false)]
    [InlineData("https://user:pass@claude.ai/callback", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("/relative/path", false)]
    public void OAuthClient_IsAllowedRedirectUri_EnforcesHttpsOrLocalLoopback(string uri, bool expected)
    {
        Assert.Equal(expected, OAuthClient.IsAllowedRedirectUri(uri));
    }

    [Fact]
    public void OAuthClient_Register_DeduplicatesAndRequiresExactRedirectMatch()
    {
        var client = OAuthClient.Register(
            "lw_cli_test123",
            "  Claude  ",
            ["https://claude.ai/api/mcp/auth_callback", "https://claude.ai/api/mcp/auth_callback"],
            Now);

        Assert.Equal("Claude", client.ClientName);
        Assert.Single(client.RedirectUris);
        Assert.True(client.IsRedirectUriRegistered("https://claude.ai/api/mcp/auth_callback"));
        Assert.False(client.IsRedirectUriRegistered("https://claude.ai/api/mcp/auth_callback?extra=1"));
        Assert.False(client.IsRedirectUriRegistered("https://claude.ai/api/mcp/auth_callback/"));
    }

    [Fact]
    public void OAuthClient_Register_RejectsInvalidOrTooManyRedirectUris()
    {
        Assert.Throws<OAuthProtocolException>(() =>
            OAuthClient.Register("lw_cli_1", "Bad", ["http://remote.example.com/cb"], Now));

        string[] sixUris = Enumerable.Range(1, 6).Select(i => $"https://example.com/cb/{i}").ToArray();
        Assert.Throws<OAuthProtocolException>(() =>
            OAuthClient.Register("lw_cli_1", "TooMany", sixUris, Now));
    }

    // ─── OAuthAuthorizationCode ──────────────────────────────────────────────────

    [Fact]
    public void OAuthAuthorizationCode_Issue_SetsTwoMinuteExpiryAndSingleUse()
    {
        var code = OAuthAuthorizationCode.Issue(
            ValidHash,
            "lw_cli_1",
            UserId,
            "https://claude.ai/api/mcp/auth_callback",
            ValidChallenge,
            Resource,
            [PersonalAccessToken.McpReadScope],
            Now);

        Assert.Equal(Now.Add(OAuthAuthorizationCode.Lifetime), code.ExpiresAt);
        Assert.False(code.IsUsed);
        Assert.False(code.IsExpired(Now.AddMinutes(1)));
        Assert.True(code.IsExpired(Now.AddMinutes(2)));

        code.MarkUsed(Now.AddSeconds(30));
        Assert.True(code.IsUsed);
        Assert.Throws<OAuthProtocolException>(() => code.MarkUsed(Now.AddSeconds(31)));
    }

    [Theory]
    [InlineData("lw_oac_abcdefghijklmnopqrstuvwxyz1234567890ABCD_-_", true)]
    [InlineData("lw_oac_short", false)]
    [InlineData("lw_pat_abcdefghijklmnopqrstuvwxyz1234567890ABCD_-_", false)]
    public void OAuthAuthorizationCode_HasValidPlainCodeFormat_ChecksPrefixLengthAndCharset(string plain, bool expected)
    {
        Assert.Equal(expected, OAuthAuthorizationCode.HasValidPlainCodeFormat(plain));
    }

    // ─── OAuthRefreshToken ───────────────────────────────────────────────────────

    [Fact]
    public void OAuthRefreshToken_Rotate_PreservesFamilyAndTracksGraceWindow()
    {
        Guid familyId = Guid.CreateVersion7();
        var first = OAuthRefreshToken.CreateInitial(
            familyId,
            ValidHash,
            "lw_cli_1",
            "Claude",
            UserId,
            [PersonalAccessToken.McpReadScope],
            Resource,
            Now);

        Assert.True(first.IsActive(Now));

        var second = first.Rotate(ValidHash + "2", Now.AddHours(1));

        Assert.Equal(familyId, second.FamilyId);
        Assert.Equal("Claude", second.ClientName);
        Assert.True(first.IsRotated);
        Assert.False(first.IsActive(Now.AddHours(1)));
        Assert.True(second.IsActive(Now.AddHours(1)));

        // Within 10s grace window: not considered outside grace window
        Assert.False(first.IsReplayOutsideGraceWindow(Now.AddHours(1).AddSeconds(5)));
        // After 10s grace window: theft/replay detected
        Assert.True(first.IsReplayOutsideGraceWindow(Now.AddHours(1).AddSeconds(11)));
    }

    [Theory]
    [InlineData("lw_ort_abcdefghijklmnopqrstuvwxyz1234567890ABCD_-_", true)]
    [InlineData("lw_ort_short", false)]
    [InlineData("lw_oac_abcdefghijklmnopqrstuvwxyz1234567890ABCD_-_", false)]
    public void OAuthRefreshToken_HasValidPlainTokenFormat_ChecksPrefixLengthAndCharset(string plain, bool expected)
    {
        Assert.Equal(expected, OAuthRefreshToken.HasValidPlainTokenFormat(plain));
    }
}
