using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;

namespace LightWeight.Auth.Tests.Domain;

public class PersonalAccessTokenTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly DateTime Now = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
    private const string Prefix = "lw_pat_abc1234";
    private const string Hash = "ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789";

    private static PersonalAccessToken BuildToken
    (
        string name = "Claude Code",
        DateTime? expiresAt = null,
        int activeCount = 0
    ) => PersonalAccessToken.Create(
        UserId,
        name,
        Prefix,
        Hash,
        [PersonalAccessToken.McpReadScope],
        Now,
        expiresAt,
        activeCount);

    [Fact]
    public void Create_ValidInput_SetsPropertiesAndTrimsName()
    {
        var token = BuildToken("  Claude Code  ", Now.AddDays(30));

        Assert.NotEqual(Guid.Empty, token.Id);
        Assert.Equal(UserId, token.UserId);
        Assert.Equal("Claude Code", token.Name);
        Assert.Equal(Prefix, token.TokenPrefix);
        Assert.Equal(Hash, token.TokenHash);
        Assert.Equal([PersonalAccessToken.McpReadScope], token.GetScopes());
        Assert.Equal(Now, token.CreatedAt);
        Assert.Equal(Now.AddDays(30), token.ExpiresAt);
        Assert.Null(token.LastUsedAt);
        Assert.Null(token.RevokedAt);
        Assert.True(token.IsActive(Now));
    }

    [Fact]
    public void Create_EmptyUserId_Throws()
    {
        Assert.Throws<PersonalAccessTokenUserRequiredException>(() =>
            PersonalAccessToken.Create(Guid.Empty, "Test", Prefix, Hash, [PersonalAccessToken.McpReadScope], Now, null, 0));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankName_Throws(string name)
    {
        Assert.Throws<PersonalAccessTokenNameInvalidException>(() => BuildToken(name: name));
    }

    [Fact]
    public void Create_NameTooLong_Throws()
    {
        string tooLong = new('a', PersonalAccessToken.MaxNameLength + 1);
        Assert.Throws<PersonalAccessTokenNameInvalidException>(() => BuildToken(name: tooLong));
    }

    [Fact]
    public void Create_InvalidScope_Throws()
    {
        Assert.Throws<PersonalAccessTokenScopeInvalidException>(() =>
            PersonalAccessToken.Create(UserId, "Test", Prefix, Hash, ["admin:all"], Now, null, 0));
    }

    [Fact]
    public void Create_ExpirationNotInFuture_Throws()
    {
        Assert.Throws<PersonalAccessTokenExpirationInvalidException>(() => BuildToken(expiresAt: Now));
        Assert.Throws<PersonalAccessTokenExpirationInvalidException>(() => BuildToken(expiresAt: Now.AddMinutes(-1)));
    }

    [Fact]
    public void Create_ActiveLimitReached_Throws()
    {
        Assert.Throws<PersonalAccessTokenLimitReachedException>(() =>
            BuildToken(activeCount: PersonalAccessToken.MaxActiveTokensPerUser));
    }

    [Fact]
    public void IsActive_FalseWhenExpiredOrRevoked()
    {
        var expiring = BuildToken(expiresAt: Now.AddHours(1));
        Assert.True(expiring.IsActive(Now.AddMinutes(59)));
        Assert.False(expiring.IsActive(Now.AddHours(1)));

        var revocable = BuildToken();
        revocable.Revoke(Now.AddMinutes(5));
        Assert.True(revocable.IsRevoked);
        Assert.False(revocable.IsActive(Now.AddMinutes(5)));
    }

    [Fact]
    public void Revoke_Twice_Throws()
    {
        var token = BuildToken();
        token.Revoke(Now.AddMinutes(1));

        Assert.Throws<PersonalAccessTokenAlreadyRevokedException>(() => token.Revoke(Now.AddMinutes(2)));
    }

    [Fact]
    public void MarkUsed_UpdatesFirstTimeAndThrottlesSubsequentWrites()
    {
        var token = BuildToken();

        Assert.True(token.MarkUsed(Now.AddMinutes(1)));
        Assert.Equal(Now.AddMinutes(1), token.LastUsedAt);

        // Within throttle window (< 5 minutes): no update
        Assert.False(token.MarkUsed(Now.AddMinutes(4)));
        Assert.Equal(Now.AddMinutes(1), token.LastUsedAt);

        // At or beyond throttle window (>= 5 minutes): updates
        Assert.True(token.MarkUsed(Now.AddMinutes(6)));
        Assert.Equal(Now.AddMinutes(6), token.LastUsedAt);
    }

    [Fact]
    public void MarkUsed_WhenRevoked_ReturnsFalse()
    {
        var token = BuildToken();
        token.Revoke(Now.AddMinutes(1));

        Assert.False(token.MarkUsed(Now.AddMinutes(2)));
        Assert.Null(token.LastUsedAt);
    }

    [Theory]
    [InlineData("lw_pat_abcdefghijklmnopqrstuvwxyz1234567890ABCD_-_", true)]
    [InlineData("lw_pat_short", false)]
    [InlineData("lw_pat_abcdefghijklmnopqrstuvwxyz1234567890ABCDEFG1", false)] // 51 chars
    [InlineData("lw_pat_abcdefghijklmnopqrstuvwxyz1234567890ABCD+/=", false)] // non-Base64Url chars
    [InlineData("not_pat_abcdefghijklmnopqrstuvwxyz1234567890ABCDEF", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void HasValidPlainFormat_ChecksPrefixLengthAndBase64UrlCharset(string? candidate, bool expected)
    {
        Assert.Equal(expected, PersonalAccessToken.HasValidPlainFormat(candidate));
    }
}
