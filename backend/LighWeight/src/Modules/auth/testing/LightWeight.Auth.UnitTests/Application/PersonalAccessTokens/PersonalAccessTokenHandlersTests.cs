using LightWeight.Auth.Application.Commands.PersonalAccessTokens.CreatePersonalAccessToken;
using LightWeight.Auth.Application.Commands.PersonalAccessTokens.RevokePersonalAccessToken;
using LightWeight.Auth.Application.Exceptions;
using LightWeight.Auth.Application.Queries.PersonalAccessTokens.GetUserPersonalAccessTokens;
using LightWeight.Auth.Application.Queries.PersonalAccessTokens.ValidatePersonalAccessToken;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Services;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Types;
using NSubstitute;

namespace LightWeight.Auth.Tests.Application.PersonalAccessTokens;

public class PersonalAccessTokenHandlersTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly DateTime Now = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
    private const string PlainToken = "lw_pat_abcdefghijklmnopqrstuvwxyz1234567890ABCDEFG";
    private const string TokenPrefix = "lw_pat_abcdefg";
    private const string TokenHash = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    private readonly IPersonalAccessTokenRepository _repository = Substitute.For<IPersonalAccessTokenRepository>();
    private readonly IPersonalAccessTokenGenerator _generator = Substitute.For<IPersonalAccessTokenGenerator>();
    private readonly IAuthUnitOfWork _uow = Substitute.For<IAuthUnitOfWork>();
    private readonly IClock _clock = Substitute.For<IClock>();

    public PersonalAccessTokenHandlersTests()
    {
        _clock.UtcNow.Returns(Now);
        _generator.Generate().Returns(new GeneratedPersonalAccessToken(PlainToken, TokenPrefix, TokenHash));
        _generator.Hash(PlainToken).Returns(TokenHash);
    }

    // ─── Create ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_PersistsHashedTokenAndReturnsPlainTokenOnce()
    {
        _repository.CountActiveByUserIdAsync(UserId, Now, Arg.Any<CancellationToken>()).Returns(2);
        PersonalAccessToken? captured = null;
        await _repository.AddAsync(Arg.Do<PersonalAccessToken>(t => captured = t), Arg.Any<CancellationToken>());

        var handler = new CreatePersonalAccessTokenCommandHandler(_repository, _generator, _uow, _clock);

        CreatePersonalAccessTokenResult result = await handler.HandleAsync(
            new CreatePersonalAccessTokenCommand(UserId, "Claude Code", Now.AddDays(90)));

        Assert.NotNull(captured);
        Assert.Equal(TokenHash, captured!.TokenHash);
        Assert.Equal(TokenPrefix, captured.TokenPrefix);
        Assert.Equal(PlainToken, result.PlainToken);
        Assert.Equal(TokenPrefix, result.TokenPrefix);
        Assert.Equal([PersonalAccessToken.McpReadScope], result.Scopes);
        Assert.Equal(Now.AddDays(90), result.ExpiresAt);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, "mcp:read")]
    [InlineData(true, "mcp:read training:write")]
    public async Task Create_CanWriteOnlyWhenTheUserAllowsIt(bool allowTrainingWrite, string scopes)
    {
        var handler = new CreatePersonalAccessTokenCommandHandler(_repository, _generator, _uow, _clock);

        CreatePersonalAccessTokenResult result = await handler.HandleAsync(
            new CreatePersonalAccessTokenCommand(UserId, "Claude Code", AllowTrainingWrite: allowTrainingWrite));

        Assert.Equal(scopes, string.Join(' ', result.Scopes));
        await _repository.Received(1).AddAsync(Arg.Is<PersonalAccessToken>(t => t.Scopes == scopes), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_WhenLimitReached_ThrowsWithoutSaving()
    {
        _repository.CountActiveByUserIdAsync(UserId, Now, Arg.Any<CancellationToken>())
            .Returns(PersonalAccessToken.MaxActiveTokensPerUser);

        var handler = new CreatePersonalAccessTokenCommandHandler(_repository, _generator, _uow, _clock);

        await Assert.ThrowsAsync<PersonalAccessTokenLimitReachedException>(() =>
            handler.HandleAsync(new CreatePersonalAccessTokenCommand(UserId, "Overflow")));

        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void CreateValidator_RejectsBlankOrOverlongName()
    {
        var validator = new CreatePersonalAccessTokenCommandValidator();

        Assert.False(validator.Validate(new CreatePersonalAccessTokenCommand(UserId, "   ")).IsValid);
        Assert.False(validator.Validate(new CreatePersonalAccessTokenCommand(UserId, new string('x', PersonalAccessToken.MaxNameLength + 1))).IsValid);
        Assert.True(validator.Validate(new CreatePersonalAccessTokenCommand(UserId, "Gemini CLI")).IsValid);
    }

    // ─── Revoke ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Revoke_MarksTokenRevokedAndSaves()
    {
        var token = PersonalAccessToken.Create(UserId, "Cursor", TokenPrefix, TokenHash, [PersonalAccessToken.McpReadScope], Now.AddDays(-1), null, 0);
        _repository.GetByIdAsync(token.Id, UserId, Arg.Any<CancellationToken>()).Returns(token);

        var handler = new RevokePersonalAccessTokenCommandHandler(_repository, _uow, _clock);

        await handler.HandleAsync(new RevokePersonalAccessTokenCommand(UserId, token.Id));

        Assert.Equal(Now, token.RevokedAt);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Revoke_MissingOrOtherUsersToken_ThrowsNotFound()
    {
        _repository.GetByIdAsync(Arg.Any<Guid>(), UserId, Arg.Any<CancellationToken>())
            .Returns((PersonalAccessToken?)null);

        var handler = new RevokePersonalAccessTokenCommandHandler(_repository, _uow, _clock);

        await Assert.ThrowsAsync<PersonalAccessTokenNotFoundException>(() =>
            handler.HandleAsync(new RevokePersonalAccessTokenCommand(UserId, Guid.CreateVersion7())));

        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ─── List ────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetUserTokens_ReturnsNewestFirstWithActiveState()
    {
        var older = PersonalAccessToken.Create(UserId, "Older", TokenPrefix, TokenHash, [PersonalAccessToken.McpReadScope], Now.AddDays(-10), null, 0);
        older.Revoke(Now.AddDays(-2));
        var newer = PersonalAccessToken.Create(UserId, "Newer", TokenPrefix, TokenHash + "X", [PersonalAccessToken.McpReadScope], Now.AddDays(-1), null, 0);

        _repository.GetByUserIdAsync(UserId, Arg.Any<CancellationToken>()).Returns([older, newer]);

        var handler = new GetUserPersonalAccessTokensQueryHandler(_repository, _clock);

        List<PersonalAccessTokenSummary> list = await handler.HandleAsync(new GetUserPersonalAccessTokensQuery(UserId));

        Assert.Equal(2, list.Count);
        Assert.Equal("Newer", list[0].Name);
        Assert.True(list[0].IsActive);
        Assert.Equal("Older", list[1].Name);
        Assert.False(list[1].IsActive);
    }

    // ─── Validate ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Validate_ValidActiveToken_ReturnsUserAndScopesAndThrottlesLastUsedWrite()
    {
        var token = PersonalAccessToken.Create(UserId, "Claude Code", TokenPrefix, TokenHash, [PersonalAccessToken.McpReadScope], Now.AddDays(-1), null, 0);
        _repository.GetByHashAsync(TokenHash, Arg.Any<CancellationToken>()).Returns(token);

        var handler = new ValidatePersonalAccessTokenQueryHandler(_repository, _generator, _uow, _clock);

        // First call: updates LastUsedAt and saves
        ValidatedPersonalAccessTokenResult? first = await handler.HandleAsync(new ValidatePersonalAccessTokenQuery(PlainToken));
        Assert.NotNull(first);
        Assert.Equal(UserId, first!.UserId);
        Assert.Equal([PersonalAccessToken.McpReadScope], first.Scopes);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        // Second call 1 minute later: still valid, no extra SaveChanges
        _clock.UtcNow.Returns(Now.AddMinutes(1));
        ValidatedPersonalAccessTokenResult? second = await handler.HandleAsync(new ValidatePersonalAccessTokenQuery(PlainToken));
        Assert.NotNull(second);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Validate_WrongPrefixRevokedOrExpired_ReturnsNull()
    {
        var handler = new ValidatePersonalAccessTokenQueryHandler(_repository, _generator, _uow, _clock);

        // Wrong prefix or malformed length: does not hash or touch repository
        Assert.Null(await handler.HandleAsync(new ValidatePersonalAccessTokenQuery("eyJhbGciOiJIUzI1NiJ9.jwt")));
        Assert.Null(await handler.HandleAsync(new ValidatePersonalAccessTokenQuery("lw_pat_too_short")));
        _generator.DidNotReceive().Hash(Arg.Any<string>());
        await _repository.DidNotReceive().GetByHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

        // Revoked token
        var revoked = PersonalAccessToken.Create(UserId, "Revoked", TokenPrefix, TokenHash, [PersonalAccessToken.McpReadScope], Now.AddDays(-2), null, 0);
        revoked.Revoke(Now.AddDays(-1));
        _repository.GetByHashAsync(TokenHash, Arg.Any<CancellationToken>()).Returns(revoked);
        Assert.Null(await handler.HandleAsync(new ValidatePersonalAccessTokenQuery(PlainToken)));

        // Expired token
        var expired = PersonalAccessToken.Create(UserId, "Expired", TokenPrefix, TokenHash, [PersonalAccessToken.McpReadScope], Now.AddDays(-2), Now.AddMinutes(-5), 0);
        _repository.GetByHashAsync(TokenHash, Arg.Any<CancellationToken>()).Returns(expired);
        Assert.Null(await handler.HandleAsync(new ValidatePersonalAccessTokenQuery(PlainToken)));

        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
