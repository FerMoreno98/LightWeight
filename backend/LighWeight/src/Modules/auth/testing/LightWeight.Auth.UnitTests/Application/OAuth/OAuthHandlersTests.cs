using LightWeight.Auth.Application.Commands.OAuth.ApproveOAuthAuthorization;
using LightWeight.Auth.Application.Commands.OAuth.ExchangeOAuthCode;
using LightWeight.Auth.Application.Commands.OAuth.RefreshOAuthToken;
using LightWeight.Auth.Application.Commands.OAuth.RegisterOAuthClient;
using LightWeight.Auth.Application.Commands.OAuth.RevokeOAuthToken;
using LightWeight.Auth.Application.Commands.OAuth.RevokeUserOAuthConnection;
using LightWeight.Auth.Application.Exceptions;
using LightWeight.Auth.Application.Queries.OAuth.GetOAuthAuthorizationInfo;
using LightWeight.Auth.Application.Queries.OAuth.GetUserOAuthConnections;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Services;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Types;
using NSubstitute;

namespace LightWeight.Auth.Tests.Application.OAuth;

public class OAuthHandlersTests
{
    private static readonly DateTime Now = new(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.CreateVersion7();
    private const string ClientId = "lw_cli_claude_test_123456";
    private const string RedirectUri = "https://claude.ai/api/mcp/auth_callback";
    private const string Issuer = "https://lightweight.example.com";
    private const string Resource = "https://lightweight.example.com/api/mcp";
    private const string Challenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";
    private const string Verifier = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
    private const string PlainCode = "lw_oac_abcdefghijklmnopqrstuvwxyz1234567890ABCDEFG";
    private const string CodeHash = "CODEHASH0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF01234567";
    private const string PlainRefresh1 = "lw_ort_abcdefghijklmnopqrstuvwxyz1234567890ABCDEFG";
    private const string RefreshHash1 = "REFHASH10123456789ABCDEF0123456789ABCDEF0123456789ABCDEF01234567";
    private const string PlainRefresh2 = "lw_ort_ZYXWVUTSRQPONMLKJIHGFEDCBA0987654321abcdefg";
    private const string RefreshHash2 = "REFHASH20123456789ABCDEF0123456789ABCDEF0123456789ABCDEF01234567";

    private readonly IOAuthClientRepository _clients = Substitute.For<IOAuthClientRepository>();
    private readonly IOAuthAuthorizationCodeRepository _codes = Substitute.For<IOAuthAuthorizationCodeRepository>();
    private readonly IOAuthRefreshTokenRepository _refreshTokens = Substitute.For<IOAuthRefreshTokenRepository>();
    private readonly IOAuthTokenService _tokenService = Substitute.For<IOAuthTokenService>();
    private readonly IOAuthSettings _settings = Substitute.For<IOAuthSettings>();
    private readonly IAuthUnitOfWork _uow = Substitute.For<IAuthUnitOfWork>();
    private readonly IClock _clock = Substitute.For<IClock>();

    public OAuthHandlersTests()
    {
        _clock.UtcNow.Returns(Now);
        _settings.Issuer.Returns(Issuer);
        _settings.McpResourceUri.Returns(Resource);
        _settings.FrontendBaseUrl.Returns(Issuer);
        _settings.AccessTokenLifetimeSeconds.Returns(3600);

        _tokenService.GenerateClientId().Returns(ClientId);
        _tokenService.GenerateAuthorizationCode().Returns(new GeneratedOAuthSecret(PlainCode, CodeHash));
        _tokenService.GenerateRefreshToken().Returns(new GeneratedOAuthSecret(PlainRefresh1, RefreshHash1));
        _tokenService.HashSecret(PlainCode).Returns(CodeHash);
        _tokenService.HashSecret(PlainRefresh1).Returns(RefreshHash1);
        _tokenService.HashSecret(PlainRefresh2).Returns(RefreshHash2);
        _tokenService.VerifyPkceS256(Verifier, Challenge).Returns(true);
        _tokenService.CreateMcpAccessToken(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<string>(), Arg.Any<DateTime>())
            .Returns("eyJ.mcp.jwt");
    }

    private static OAuthClient BuildClient()
        => OAuthClient.Register(ClientId, "Claude", [RedirectUri], Now.AddDays(-1));

    // ─── DCR ─────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task RegisterClient_ValidPublicClient_PersistsAndFallsBackNameToHost()
    {
        var handler = new RegisterOAuthClientCommandHandler(_clients, _tokenService, _uow, _clock);

        RegisterOAuthClientResult result = await handler.HandleAsync(
            new RegisterOAuthClientCommand(null, [RedirectUri]));

        Assert.Equal(ClientId, result.ClientId);
        Assert.Equal("claude.ai", result.ClientName);
        Assert.Equal("none", result.TokenEndpointAuthMethod);
        await _clients.Received(1).AddAsync(Arg.Any<OAuthClient>(), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterClient_ConfidentialClientOrBadGrant_Throws()
    {
        var handler = new RegisterOAuthClientCommandHandler(_clients, _tokenService, _uow, _clock);

        var ex = await Assert.ThrowsAsync<OAuthProtocolException>(() =>
            handler.HandleAsync(new RegisterOAuthClientCommand("Bad", [RedirectUri], TokenEndpointAuthMethod: "client_secret_basic")));
        Assert.Equal("invalid_client_metadata", ex.ErrorCode);

        await Assert.ThrowsAsync<OAuthProtocolException>(() =>
            handler.HandleAsync(new RegisterOAuthClientCommand("Bad", [RedirectUri], GrantTypes: ["client_credentials"])));
    }

    // ─── Authorize info & approve ────────────────────────────────────────────────

    [Fact]
    public async Task GetAuthorizationInfo_ValidRequest_ReturnsClientAndRedirectHost()
    {
        _clients.GetByClientIdAsync(ClientId, Arg.Any<CancellationToken>()).Returns(BuildClient());
        var handler = new GetOAuthAuthorizationInfoQueryHandler(_clients, _settings);

        OAuthAuthorizationInfoResult info = await handler.HandleAsync(
            new GetOAuthAuthorizationInfoQuery(ClientId, RedirectUri, "code", Challenge, "S256", null, Resource + "/"));

        Assert.Equal("Claude", info.ClientName);
        Assert.Equal("claude.ai", info.RedirectHost);
        Assert.Equal([PersonalAccessToken.McpReadScope], info.Scopes);
        Assert.Equal(Resource, info.Resource);
        Assert.Equal(Issuer, info.Issuer);
    }

    [Fact]
    public async Task GetAuthorizationInfo_PlainPkceOrWrongResource_Throws()
    {
        _clients.GetByClientIdAsync(ClientId, Arg.Any<CancellationToken>()).Returns(BuildClient());
        var handler = new GetOAuthAuthorizationInfoQueryHandler(_clients, _settings);

        await Assert.ThrowsAsync<OAuthProtocolException>(() =>
            handler.HandleAsync(new GetOAuthAuthorizationInfoQuery(ClientId, RedirectUri, "code", Challenge, "plain", "mcp:read", Resource)));

        var targetEx = await Assert.ThrowsAsync<OAuthProtocolException>(() =>
            handler.HandleAsync(new GetOAuthAuthorizationInfoQuery(ClientId, RedirectUri, "code", Challenge, "S256", "mcp:read", "https://other.example.com/api/mcp")));
        Assert.Equal("invalid_target", targetEx.ErrorCode);
    }

    [Fact]
    public async Task ApproveAuthorization_PersistsHashedCodeAndBuildsCallbackWithStateAndIss()
    {
        _clients.GetByClientIdAsync(ClientId, Arg.Any<CancellationToken>()).Returns(BuildClient());
        var handler = new ApproveOAuthAuthorizationCommandHandler(_clients, _codes, _tokenService, _settings, _uow, _clock);

        ApproveOAuthAuthorizationResult result = await handler.HandleAsync(
            new ApproveOAuthAuthorizationCommand(UserId, ClientId, RedirectUri, "code", Challenge, "S256", "mcp:read", "xyz-state", Resource));

        Assert.StartsWith($"{RedirectUri}?", result.RedirectUrl);
        Assert.Contains($"code={Uri.EscapeDataString(PlainCode)}", result.RedirectUrl);
        Assert.Contains("state=xyz-state", result.RedirectUrl);
        Assert.Contains($"iss={Uri.EscapeDataString(Issuer)}", result.RedirectUrl);
        await _codes.Received(1).AddAsync(Arg.Is<OAuthAuthorizationCode>(c => c.CodeHash == CodeHash), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, "mcp:read")]
    [InlineData("mcp:read", "mcp:read")]
    [InlineData("training:write mcp:read", "mcp:read training:write")]
    [InlineData("training:write", "mcp:read training:write")]
    public async Task ApproveAuthorization_GrantsWritingOnlyWhenAsked(string? scope, string granted)
    {
        _clients.GetByClientIdAsync(ClientId, Arg.Any<CancellationToken>()).Returns(BuildClient());
        var info = new GetOAuthAuthorizationInfoQueryHandler(_clients, _settings);
        var approve = new ApproveOAuthAuthorizationCommandHandler(_clients, _codes, _tokenService, _settings, _uow, _clock);

        OAuthAuthorizationInfoResult shown = await info.HandleAsync(
            new GetOAuthAuthorizationInfoQuery(ClientId, RedirectUri, "code", Challenge, "S256", scope, Resource));
        await approve.HandleAsync(
            new ApproveOAuthAuthorizationCommand(UserId, ClientId, RedirectUri, "code", Challenge, "S256", scope, "s", Resource));

        Assert.Equal(granted, string.Join(' ', shown.Scopes));
        await _codes.Received(1).AddAsync(Arg.Is<OAuthAuthorizationCode>(c => c.Scopes == granted), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApproveAuthorization_UnknownScope_Throws()
    {
        _clients.GetByClientIdAsync(ClientId, Arg.Any<CancellationToken>()).Returns(BuildClient());
        var handler = new ApproveOAuthAuthorizationCommandHandler(_clients, _codes, _tokenService, _settings, _uow, _clock);

        var ex = await Assert.ThrowsAsync<OAuthProtocolException>(() => handler.HandleAsync(
            new ApproveOAuthAuthorizationCommand(UserId, ClientId, RedirectUri, "code", Challenge, "S256", "mcp:read nutrition:write", "s", Resource)));

        Assert.Equal("invalid_scope", ex.ErrorCode);
        await _codes.DidNotReceive().AddAsync(Arg.Any<OAuthAuthorizationCode>(), Arg.Any<CancellationToken>());
    }

    // ─── Code exchange ───────────────────────────────────────────────────────────

    [Fact]
    public async Task ExchangeCode_ValidPkce_IssuesAccessAndRefreshTokens()
    {
        var code = OAuthAuthorizationCode.Issue(CodeHash, ClientId, UserId, RedirectUri, Challenge, Resource, [PersonalAccessToken.McpReadScope], Now.AddSeconds(-20));
        _codes.GetByCodeHashAsync(CodeHash, Arg.Any<CancellationToken>()).Returns(code);
        _clients.GetByClientIdAsync(ClientId, Arg.Any<CancellationToken>()).Returns(BuildClient());

        var handler = new ExchangeOAuthCodeCommandHandler(_codes, _clients, _refreshTokens, _tokenService, _settings, _uow, _clock);

        OAuthTokenResult result = await handler.HandleAsync(
            new ExchangeOAuthCodeCommand(PlainCode, ClientId, RedirectUri, Verifier, Resource));

        Assert.Equal("eyJ.mcp.jwt", result.AccessToken);
        Assert.Equal("Bearer", result.TokenType);
        Assert.Equal(3600, result.ExpiresIn);
        Assert.Equal(PlainRefresh1, result.RefreshToken);
        Assert.Equal(PersonalAccessToken.McpReadScope, result.Scope);
        Assert.True(code.IsUsed);
        await _refreshTokens.Received(1).AddAsync(Arg.Is<OAuthRefreshToken>(t => t.FamilyId == code.FamilyId), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExchangeCode_ReplayOfUsedCode_RevokesIssuedRefreshFamily()
    {
        var code = OAuthAuthorizationCode.Issue(CodeHash, ClientId, UserId, RedirectUri, Challenge, Resource, [PersonalAccessToken.McpReadScope], Now.AddSeconds(-30));
        code.MarkUsed(Now.AddSeconds(-10));
        var issuedRefresh = OAuthRefreshToken.CreateInitial(code.FamilyId, RefreshHash1, ClientId, "Claude", UserId, [PersonalAccessToken.McpReadScope], Resource, Now.AddSeconds(-10));

        _codes.GetByCodeHashAsync(CodeHash, Arg.Any<CancellationToken>()).Returns(code);
        _refreshTokens.GetByFamilyIdAsync(code.FamilyId, Arg.Any<CancellationToken>()).Returns([issuedRefresh]);

        var handler = new ExchangeOAuthCodeCommandHandler(_codes, _clients, _refreshTokens, _tokenService, _settings, _uow, _clock);

        var ex = await Assert.ThrowsAsync<OAuthProtocolException>(() =>
            handler.HandleAsync(new ExchangeOAuthCodeCommand(PlainCode, ClientId, RedirectUri, Verifier, Resource)));

        Assert.Equal("invalid_grant", ex.ErrorCode);
        Assert.True(issuedRefresh.IsRevoked);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExchangeCode_WrongPkceVerifier_RejectsWithoutMarkingUsed()
    {
        var code = OAuthAuthorizationCode.Issue(CodeHash, ClientId, UserId, RedirectUri, Challenge, Resource, [PersonalAccessToken.McpReadScope], Now.AddSeconds(-10));
        _codes.GetByCodeHashAsync(CodeHash, Arg.Any<CancellationToken>()).Returns(code);
        _tokenService.VerifyPkceS256(Verifier, Challenge).Returns(false);

        var handler = new ExchangeOAuthCodeCommandHandler(_codes, _clients, _refreshTokens, _tokenService, _settings, _uow, _clock);

        var ex = await Assert.ThrowsAsync<OAuthProtocolException>(() =>
            handler.HandleAsync(new ExchangeOAuthCodeCommand(PlainCode, ClientId, RedirectUri, Verifier, Resource)));

        Assert.Equal("invalid_grant", ex.ErrorCode);
        Assert.False(code.IsUsed);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ─── Refresh rotation & theft detection ──────────────────────────────────────

    [Fact]
    public async Task RefreshToken_Active_RotatesAndReturnsFreshTokens()
    {
        var initial = OAuthRefreshToken.CreateInitial(Guid.CreateVersion7(), RefreshHash1, ClientId, "Claude", UserId, [PersonalAccessToken.McpReadScope], Resource, Now.AddDays(-1));
        _refreshTokens.GetByTokenHashAsync(RefreshHash1, Arg.Any<CancellationToken>()).Returns(initial);
        _tokenService.GenerateRefreshToken().Returns(new GeneratedOAuthSecret(PlainRefresh2, RefreshHash2));

        var handler = new RefreshOAuthTokenCommandHandler(_refreshTokens, _tokenService, _settings, _uow, _clock);

        OAuthTokenResult result = await handler.HandleAsync(new RefreshOAuthTokenCommand(PlainRefresh1, ClientId, Resource));

        Assert.Equal(PlainRefresh2, result.RefreshToken);
        Assert.True(initial.IsRotated);
        await _refreshTokens.Received(1).AddAsync(Arg.Is<OAuthRefreshToken>(t => t.TokenHash == RefreshHash2 && t.FamilyId == initial.FamilyId), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("mcp:read")]
    [InlineData("mcp:read training:write")]
    public async Task RefreshToken_KeepsExactlyTheScopesTheUserGranted(string scopes)
    {
        var initial = OAuthRefreshToken.CreateInitial(Guid.CreateVersion7(), RefreshHash1, ClientId, "Claude", UserId, scopes.Split(' '), Resource, Now.AddDays(-1));
        _refreshTokens.GetByTokenHashAsync(RefreshHash1, Arg.Any<CancellationToken>()).Returns(initial);
        _tokenService.GenerateRefreshToken().Returns(new GeneratedOAuthSecret(PlainRefresh2, RefreshHash2));
        var handler = new RefreshOAuthTokenCommandHandler(_refreshTokens, _tokenService, _settings, _uow, _clock);

        OAuthTokenResult result = await handler.HandleAsync(new RefreshOAuthTokenCommand(PlainRefresh1, ClientId, Resource));

        Assert.Equal(scopes, result.Scope);
        await _refreshTokens.Received(1).AddAsync(Arg.Is<OAuthRefreshToken>(t => t.Scopes == scopes), Arg.Any<CancellationToken>());
        _tokenService.Received(1).CreateMcpAccessToken(UserId, ClientId,
            Arg.Is<IReadOnlyCollection<string>>(s => string.Join(' ', s) == scopes), Resource, Now);
    }

    [Fact]
    public async Task RefreshToken_RotatedReplay_RespectsGraceWindowThenRevokesFamily()
    {
        var initial = OAuthRefreshToken.CreateInitial(Guid.CreateVersion7(), RefreshHash1, ClientId, "Claude", UserId, [PersonalAccessToken.McpReadScope], Resource, Now.AddDays(-1));
        var sibling = initial.Rotate(RefreshHash2, Now.AddSeconds(-5));
        _refreshTokens.GetByTokenHashAsync(RefreshHash1, Arg.Any<CancellationToken>()).Returns(initial);
        _refreshTokens.GetByFamilyIdAsync(initial.FamilyId, Arg.Any<CancellationToken>()).Returns([initial, sibling]);

        var handler = new RefreshOAuthTokenCommandHandler(_refreshTokens, _tokenService, _settings, _uow, _clock);

        // Inside 10s grace window: rejected, sibling stays active
        await Assert.ThrowsAsync<OAuthProtocolException>(() =>
            handler.HandleAsync(new RefreshOAuthTokenCommand(PlainRefresh1, ClientId)));
        Assert.False(sibling.IsRevoked);

        // Outside 10s grace window: theft detected -> whole family revoked
        _clock.UtcNow.Returns(Now.AddSeconds(20));
        await Assert.ThrowsAsync<OAuthProtocolException>(() =>
            handler.HandleAsync(new RefreshOAuthTokenCommand(PlainRefresh1, ClientId)));
        Assert.True(sibling.IsRevoked);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ─── Revocation & connections list ───────────────────────────────────────────

    [Fact]
    public async Task RevokeOAuthToken_UnknownIsNoOp_AndValidRevokesFamily()
    {
        var handler = new RevokeOAuthTokenCommandHandler(_refreshTokens, _tokenService, _uow, _clock);

        await handler.HandleAsync(new RevokeOAuthTokenCommand("not-a-token"));
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var token = OAuthRefreshToken.CreateInitial(Guid.CreateVersion7(), RefreshHash1, ClientId, "Claude", UserId, [PersonalAccessToken.McpReadScope], Resource, Now.AddDays(-1));
        _refreshTokens.GetByTokenHashAsync(RefreshHash1, Arg.Any<CancellationToken>()).Returns(token);
        _refreshTokens.GetByFamilyIdAsync(token.FamilyId, Arg.Any<CancellationToken>()).Returns([token]);

        await handler.HandleAsync(new RevokeOAuthTokenCommand(PlainRefresh1, ClientId));
        Assert.True(token.IsRevoked);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UserConnections_ListAndDisconnectByOwner()
    {
        var token = OAuthRefreshToken.CreateInitial(Guid.CreateVersion7(), RefreshHash1, ClientId, "ChatGPT", UserId, [PersonalAccessToken.McpReadScope], Resource, Now.AddDays(-2));
        _refreshTokens.GetActiveByUserIdAsync(UserId, Now, Arg.Any<CancellationToken>()).Returns([token]);

        var listHandler = new GetUserOAuthConnectionsQueryHandler(_refreshTokens, _clock);
        List<UserOAuthConnectionSummary> list = await listHandler.HandleAsync(new GetUserOAuthConnectionsQuery(UserId));
        Assert.Equal("ChatGPT", Assert.Single(list).ClientName);

        var revokeHandler = new RevokeUserOAuthConnectionCommandHandler(_refreshTokens, _uow, _clock);
        _refreshTokens.GetByFamilyIdForUserAsync(Arg.Any<Guid>(), UserId, Arg.Any<CancellationToken>()).Returns([]);
        await Assert.ThrowsAsync<OAuthConnectionNotFoundException>(() =>
            revokeHandler.HandleAsync(new RevokeUserOAuthConnectionCommand(UserId, Guid.CreateVersion7())));

        _refreshTokens.GetByFamilyIdForUserAsync(token.FamilyId, UserId, Arg.Any<CancellationToken>()).Returns([token]);
        await revokeHandler.HandleAsync(new RevokeUserOAuthConnectionCommand(UserId, token.FamilyId));
        Assert.True(token.IsRevoked);
    }
}
