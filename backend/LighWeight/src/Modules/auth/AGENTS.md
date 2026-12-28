# AGENTS.md — Module: Auth

## 1. Module purpose

This module handles user identity and authentication via an OTP-only flow (no passwords). It issues access tokens (JWT) and refresh tokens (rotated on each use) to authorize access to other endpoints throughout the application. It also issues the credentials of external MCP clients: personal access tokens (PAT) and OAuth 2.1 tokens, with the `mcp:read` scope and, only if the user allows it, `training:write`.

## 2. Aggregates and entities

### `User` (AggregateRoot)
- **Invariants**:
  - Email must be unique across the system
  - A User can only have one active OtpCode at a time (pending OTPs are invalidated before creating a new one)
  - An OtpCode allows `OtpCode.MaxFailedAttempts` (5) wrong guesses; each one is saved before answering, then the code can no longer be verified and a new one must be requested
  - A DeviceToken's DeviceIdentifier must be unique per User
  - A DeviceToken can only have one active (non-revoked, non-replaced) RefreshToken at a time
- **Child entities**: `DeviceToken`, `OtpCode`, `RefreshToken`
- **Domain events it emits**: `UserCreatedDomainEvent`
- **References to other modules**: none (no external IDs)

### `DeviceToken` (Entity)
- Child of `User`
- Represents a device registered by the user
- Manages RefreshToken lifecycle (issue, validate, revoke)
- **Invariant**: `IssueRefreshToken` revokes any previously active token before issuing a new one

### `RefreshToken` (Entity)
- Child of `DeviceToken`
- 88-character base64 token, 30-day TTL
- Supports rotation: when a new token is issued from a refresh, the old one is revoked and marked with `ReplacedTokenBy`

### `OtpCode` (Entity)
- Child of `User`
- 6-digit numeric code, hashed with HMACSHA256 + salt
- Default 10-minute TTL
- One-time use only (`UsedAt` set on verification)

### `PersonalAccessToken` (AggregateRoot)
- Separate from `User` so a request finds it by hash without loading devices or OTP codes
- `lw_pat_` + 32 random bytes in Base64Url. **Only its SHA-256 hash is stored**, plus a visible prefix; the plain token is shown once
- Name up to 60 characters, optional expiration, at most 10 active per user, `mcp:read` always and `training:write` only if the user asks for it
- `MarkUsed` updates `LastUsedAt` at most every 5 minutes, to avoid one write per MCP call

### `OAuthClient`, `OAuthAuthorizationCode`, `OAuthRefreshToken` (AggregateRoots)
- `OAuthClient`: public client (no secret) registered dynamically; 1 to 5 redirect URIs, HTTPS or http on loopback, compared exactly
- `OAuthAuthorizationCode`: single use, 2 minutes, bound to client, user, redirect URI, PKCE S256 challenge, resource and scopes
- `OAuthRefreshToken`: 90 days, rotated on each use. Every rotation of one authorization shares a `FamilyId`
- Codes and refresh tokens are stored only as SHA-256 hashes

## 3. Non-obvious business rules

- **OTP-only login**: Users only sign in with the email OTP. Do NOT add password fields. PATs and OAuth tokens are not a login: they only open `/api/mcp`.
- **User creation is implicit**: A User is created on the fly when the first `SendOtpCode` command arrives for a new email. No registration endpoint exists.
- **Refresh token rotation**: Every time a refresh token is used to obtain a new access token, the old refresh token is revoked and a new one is issued. If a revoked (and replaced) token is presented again, `StolenRefreshTokenException` is thrown and answered as a 400, but **nothing is revoked yet** (see `Doc/TechnicalDebt.md`).
- **Email is the only identity**: The `sub` claim in the JWT is the UserId (GUID), but login is always by email. There is no username.
- **Access tokens are NOT revocable**: Only refresh tokens can be revoked. Access tokens are short-lived (configured via `Jwt:AccessTokenExpirationMinutes`) and left to expire.
- **JWT secret is HMAC-SHA256**: The JWT is symmetric, signed with `Jwt:Secret`. DO NOT change to asymmetric unless you update all consuming services.
- **Three authentication schemes, configured in the host**: the web JWT (default), `Pat` and `McpOAuth`. The MCP policy accepts only the last two and requires `mcp:read`; the web JWT does not open `/api/mcp`, and PAT/OAuth tokens do not open the rest of the API.
- **MCP access tokens use their own signing key**, derived from `Jwt:Secret` (`OAuthOptions.DeriveMcpSigningKey`), with `token_use = mcp_access` and `/api/mcp` as audience. They last 1 hour.
- **OAuth refresh reuse revokes the family**: a rotated token reused after a 10-second grace window revokes every token of its `FamilyId`; within the window it is only rejected. Reusing an authorization code also revokes the family.
- **OAuth errors follow the RFC format** (`OAuthProtocolException` → 400 with `error` and `error_description`), not `ProblemDetails`.
- **`DeviceTokenAddedDomainEvent` is defined but NOT yet raised** in the current code. Do not rely on it being dispatched.

## 4. Folder structure

```
auth/
├── LightWeight.Auth.Domain/
│   ├── Aggregates/            # User, PersonalAccessToken, OAuthClient, OAuthAuthorizationCode, OAuthRefreshToken
│   ├── Entities/              # OtpCode, DeviceToken, RefreshToken
│   ├── Events/                # UserCreatedDomainEvent, DeviceTokenAddedDomainEvent
│   ├── Repository/            # IUserRepository, IPersonalAccessTokenRepository, IOAuth* repositories
│   ├── Uow/                   # IAuthUnitOfWork interface
│   ├── Services/              # Interfaces: code hasher, email, JWT, PAT generator, OAuth tokens and settings
│   └── Exceptions/            # Domain exceptions (per entity)
│
├── LightWeight.Auth.Application/
│   ├── Commands/
│   │   ├── LoginOtp/
│   │   │   ├── SendOtpCode/           # Command + Handler
│   │   │   └── VerifyOtpCode/         # Command + Handler + OtpLoginResult record
│   │   ├── LoginWithRefreshToken/     # Command + Handler + LoginRefreshTokenResult
│   │   ├── Logout/                    # Command + Handler
│   │   ├── PersonalAccessTokens/      # Create, Revoke
│   │   └── OAuth/                     # RegisterClient, Approve, ExchangeCode, Refresh, Revoke, RevokeUserConnection
│   ├── Queries/                       # PersonalAccessTokens (list, validate), OAuth (authorization info, connections)
│   ├── Events/                        # UserCreatedDomainEventHandler (domain → integration event)
│   └── Exceptions/                    # Application-level exceptions
│
├── LightWeight.Auth.Infrastructure/
│   ├── Persistence/
│   │   ├── AuthDbContext.cs
│   │   ├── UnitOfWork.cs
│   │   └── Repositories/
│   │       └── UserRepository.cs, PersonalAccessTokenRepository.cs, OAuthRepositories.cs
│   ├── Configurations/           # EF Core IEntityTypeConfiguration per entity
│   ├── Migrations/               # FluentMigrator migrations (schema "auth")
│   └── Services/                 # TokenProvider, CodeHasher, EmailSender, PersonalAccessTokenGenerator, OAuthTokenService, OAuthOptions
│
├── LightWeight.Auth.Api/
│   ├── DTOs/                     # Request/response records
│   ├── AuthModule.cs             # Endpoint mapping (MapAuthEndpoints) and rate limits
│   └── OAuthEndpoints.cs         # OAuth 2.1 and discovery
│
└── testing/
    └── LightWeight.Auth.UnitTests/
        ├── Domain/               # Unit tests per entity
        └── Application/          # Handler tests
```

## 5. Database schema

- **Schema**: `auth` (PostgreSQL, managed by FluentMigrator and EF Core)
- **Tables**:
  | Table | Columns | FK |
  |-------|---------|----|
  | `auth_Users` | `Id` (guid PK), `Email` (varchar 200, unique) | -- |
  | `auth_DeviceTokens` | `Id` (guid PK), `UserId`, `DeviceIdentifier`, `DeviceName` (200), `Platform` (50), `LastSeenAt`, `CreatedAt`, `RevokedAt?` | `UserId` → `auth_Users.Id` (cascade). Unique index on `(UserId, DeviceIdentifier)`. |
  | `auth_RefreshTokens` | `Id` (guid PK), `DeviceTokenId`, `Token` (varchar 88, unique), `ExpiresAt`, `RevokedAt?`, `ReplacedTokenBy?` (88), `CreatedByIp` (45) | `DeviceTokenId` → `auth_DeviceTokens.Id` (cascade). |
  | `auth_OtpCodes` | `Id` (guid PK), `UserId`, `Hash` (255), `CreatedAt`, `ExpiresAt`, `UsedAt?` | `UserId` → `auth_Users.Id` (cascade). Index on `UserId`. |
  | `auth_PersonalAccessTokens` | `Id` (guid PK), `UserId`, `Name` (60), `TokenPrefix` (20), `TokenHash` (64, unique), `Scopes` (200), `CreatedAt`, `ExpiresAt?`, `LastUsedAt?`, `RevokedAt?` | `UserId` → `auth_Users.Id` (cascade). |
  | `auth_OAuthClients` | `Id` (guid PK), `ClientId` (64, unique), `ClientName` (100), `RedirectUris`, `CreatedAt` | -- |
  | `auth_OAuthAuthorizationCodes` | `Id` (guid PK), `FamilyId`, `CodeHash` (64, unique), `ClientId`, `UserId`, `RedirectUri` (512), `CodeChallenge` (128), `Resource` (256), `Scopes` (200), `CreatedAt`, `ExpiresAt`, `UsedAt?` | `ClientId` → `auth_OAuthClients.ClientId`, `UserId` → `auth_Users.Id` (cascade). |
  | `auth_OAuthRefreshTokens` | `Id` (guid PK), `FamilyId`, `TokenHash` (64, unique), `ClientId`, `ClientName` (100), `UserId`, `Scopes` (200), `Resource` (256), `CreatedAt`, `ExpiresAt`, `LastUsedAt?`, `RotatedAt?`, `RevokedAt?` (concurrency token) | `ClientId` → `auth_OAuthClients.ClientId`, `UserId` → `auth_Users.Id` (cascade). Indexes on `FamilyId` and `UserId`. |
- **Migrations**: located in `Infrastructure/Migrations/`, naming convention `{yyyyMMddHHmm}_{Description}.cs`

## 6. Endpoints exposed

| Method | Route | Command | Auth | Notes |
|--------|-------|---------|------|-------|
| POST | `/api/auth/otp/send` | `SendOtpCodeCommand` | Anonymous | Generates 6-digit OTP and emails it; creates User on first visit |
| POST | `/api/auth/otp/verify` | `VerifyOtpCodeCommand` | Anonymous | Verifies OTP hash, registers device, issues access+refresh tokens |
| POST | `/api/auth/refresh` | `LoginWithRefreshTokenCommand` | Anonymous | Rotates refresh token, returns new token pair |
| POST | `/api/auth/logout` | `LogoutCommand` | **Authorized** | Revokes the refresh token of the cookie (no body) and deletes the cookie; 204 even without cookie |
| GET | `/api/auth/tokens` | `GetUserPersonalAccessTokensQuery` | **Authorized** | Tokens of the user, never the secret |
| POST | `/api/auth/tokens` | `CreatePersonalAccessTokenCommand` | **Authorized** | The plain token is only returned here |
| DELETE | `/api/auth/tokens/{id}` | `RevokePersonalAccessTokenCommand` | **Authorized** | |
| GET | `/.well-known/oauth-protected-resource` (also with `/api/mcp`), `/.well-known/oauth-authorization-server` | — | Anonymous | Discovery metadata (RFC 9728 / RFC 8414) |
| POST | `/api/auth/oauth/register` | `RegisterOAuthClientCommand` | Anonymous | Dynamic client registration (RFC 7591) |
| POST | `/api/auth/oauth/token` | `ExchangeOAuthCodeCommand` / `RefreshOAuthTokenCommand` | Anonymous | Form-urlencoded; by `grant_type` |
| POST | `/api/auth/oauth/revoke` | `RevokeOAuthTokenCommand` | Anonymous | RFC 7009: always 200 |
| GET | `/api/auth/oauth/authorize-info` | `GetOAuthAuthorizationInfoQuery` | **Authorized** | Data of the consent screen |
| POST | `/api/auth/oauth/approve` | `ApproveOAuthAuthorizationCommand` | **Authorized** | Issues the authorization code |
| GET | `/api/auth/oauth/connections` | `GetUserOAuthConnectionsQuery` | **Authorized** | Connected apps |
| DELETE | `/api/auth/oauth/connections/{familyId}` | `RevokeUserOAuthConnectionCommand` | **Authorized** | Revokes the token family |

## 7. Dependencies

- **Depends on**: `LightWeight.Shared` (AggregateRoot, Entity, IDomainEvent, IMediator, ICommand, IEventPublisher, etc.)
- **Depended by**: `UserProfile` module (consumes `UserCreatedIntegrationEvent`); the host `LightWeight.App` (PAT and OAuth authentication schemes for `/api/mcp`)
- **Integration events it publishes**: `UserCreatedIntegrationEvent` (event name: `"auth.user.created.v1"`)
- **Integration events it listens to**: None

## 8. Current state

**Done:**
- User aggregate with OTP-only registration/login
- Device management with refresh token rotation
- Stolen token detection (it does not revoke sessions yet)
- Personal access tokens and OAuth 2.1 (PKCE, dynamic registration, consent, connected apps) for MCP clients. Front: `Modules/Auth/UI/oauth-authorize-page` (`/oauth/authorize`) and `mcp-tokens-card` in the profile
- Unit tests of the domain and the handlers
- FluentMigrator migrations (8 tables in `auth` schema)
- EF Core persistence with domain event dispatch via UnitOfWork
- JWT token generation (HMAC-SHA256, configurable TTL)
- Email sending via SMTP, configured by the `Smtp` section (`SmtpOptions`): `Host`, `Port`, `EnableSsl`, `Username`, `Password`, `From`, `FromName`. Development: mailpit (`mailpit:1025` in docker, no SSL, no account). Production: Gmail (`smtp.gmail.com:587`, `EnableSsl=true`, the Gmail address as `Username` and `From`, an app password as `Password`; see `.env.example`). Only the environment variables change, never the code. Without `Username` it sends without logging in
- Rate limiting per IP on `/otp/send` (5 per 10 min), `/otp/verify` (10 per 10 min), `/oauth/register` (15 per 10 min) and `/oauth/token` + `/oauth/revoke` (60 per min), 429 over the limit (`AuthModule.AddAuthRateLimiting`). Behind the proxy the IP is the user's thanks to `UseForwardedHeaders` (`ForwardedHeaders:KnownNetworks`)
- OTP email: `OtpEmail` (Application) builds the subject (with the code), the HTML (tables and inline styles, dark like the app, no images nor web fonts) and the plain text version; both are sent. The code is generated with `RandomNumberGenerator` and lasts `OtpCode.DefaultTtlMinutes`

**Pending / in progress:**
- Web sessions: react to a stolen refresh token, revoke devices and fix the refresh race between tabs (`Doc/TechnicalDebt.md` → Autenticación)
- `DeviceTokenAddedDomainEvent` is defined but not yet raised — its handler may need to be implemented when cross-module concerns arise

**Decisions an agent must NOT revert without asking:**
- OTP-only login: no passwords, no external OAuth providers (LightWeight is an OAuth *server* for MCP clients, it does not log in with Google and the like)
- MCP credentials are read-only by default. `training:write` (training planning only) is opt-in: a checkbox off by default both in the consent screen and when creating a PAT. The server advertises both scopes, because clients ask for exactly what it advertises. Supported scopes live in `McpScopes`. The endpoint only requires `mcp:read`, so each writing tool checks its own scope (`CurrentMcpUser.GetUserIdForTrainingWrite`)
- Refresh token rotation (revoke+replace on use)
- Access tokens are short-lived and NOT revocable
- Schema name is `auth`, all tables prefixed with `auth_`

## 9. Tests

- **Location**: `testing/LightWeight.Auth.UnitTests/`
- **What to cover when touching this module**: invariants of the aggregates and entities, the handlers (happy path + error cases), edge cases (expired/used/stolen tokens, duplicate devices, OAuth replay inside and outside the grace window)
- **Mocking pattern**: NSubstitute — assign to a local variable before chaining `.Returns()`. Use `FluentAssertions` for assertions.

## 10. Things NOT to do in this module

- Do NOT add password fields, password hashing, or any login other than email OTP
- Do NOT store or log PATs, authorization codes or refresh tokens of MCP clients in plain text: only their hash
- Do NOT accept PAT/OAuth tokens outside `/api/mcp`, nor add scopes without asking
- Do NOT add business logic in the Endpoint (Api layer) — only map to Command/Query and send via `IMediator`
- Do NOT create EF Core relationships in more than one `IEntityTypeConfiguration` for the same FK
- Do NOT add queries that are not about the user's own credentials
- Do NOT assume User exists before `SendOtpCode` — user creation is implicit on first OTP request
- Do NOT change JWT algorithm from HMAC-SHA256 without updating all consumers
- Do NOT add dependencies on other module's domain types — communicate only via integration events
