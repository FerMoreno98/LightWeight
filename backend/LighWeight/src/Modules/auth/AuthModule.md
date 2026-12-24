# Auth Module

Manages user identity and authentication via an **OTP-only flow** (no passwords). Issues JWT access tokens and refresh tokens (rotated on each use) to authorize access across the application. It also issues read-only credentials for external MCP clients: personal access tokens (PAT) and OAuth 2.1 tokens.

## Aggregate roots

`User` — minimal identity for authentication. Contains email, device tokens, OTP codes, and refresh tokens. Created implicitly on the first `SendOtpCode` request (no registration endpoint).

`PersonalAccessToken` — long-lived, revocable token (`lw_pat_...`) that the user creates in the profile for an MCP client. At most 10 active.

`OAuthClient`, `OAuthAuthorizationCode`, `OAuthRefreshToken` — OAuth 2.1 server for remote MCP clients (Claude.ai, ChatGPT...): public clients registered dynamically, PKCE S256 codes of 2 minutes and rotating refresh tokens of 90 days.

## Entities

| Entity | Parent | Purpose |
|--------|--------|---------|
| `OtpCode` | User | 6-digit code, hashed (HMACSHA256 + salt), 10-min TTL, one-time use |
| `DeviceToken` | User | Registered device (identifier, name, platform). Manages refresh token lifecycle |
| `RefreshToken` | DeviceToken | 88-char base64 token, 30-day TTL. Supports rotation on each use |

## Domain events

| Event | When | Payload |
|-------|------|---------|
| `UserCreatedDomainEvent` | `User.Create()` | `UserId`, `Email`, `OccurredAtUtc` |

## Integration events

| Event | When | Consumers |
|-------|------|-----------|
| `UserCreatedIntegrationEvent` | After domain event dispatch | UserProfile (no-op) |

## Endpoints

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| POST | `/api/auth/otp/send` | Anonymous | Sends 6-digit OTP via email; creates User on first visit |
| POST | `/api/auth/otp/verify` | Anonymous | Verifies OTP, registers device, returns access + refresh tokens |
| POST | `/api/auth/refresh` | Anonymous | Rotates refresh token, returns new token pair |
| POST | `/api/auth/logout` | Authorized | Revokes the refresh token of the cookie (no body) and deletes the cookie |
| GET / POST | `/api/auth/tokens` | Authorized | Lists / creates personal access tokens; the plain token is only returned on creation |
| DELETE | `/api/auth/tokens/{id}` | Authorized | Revokes a personal access token |
| GET | `/.well-known/oauth-protected-resource` (also with `/api/mcp`), `/.well-known/oauth-authorization-server` | Anonymous | Discovery metadata (RFC 9728 / RFC 8414) |
| POST | `/api/auth/oauth/register` | Anonymous | Dynamic client registration (RFC 7591) |
| POST | `/api/auth/oauth/token` | Anonymous | Exchanges a code (PKCE) or rotates a refresh token; form-urlencoded |
| POST | `/api/auth/oauth/revoke` | Anonymous | Revokes a token (RFC 7009); always 200 |
| GET | `/api/auth/oauth/authorize-info` | Authorized | Validates the request and returns what the consent screen shows |
| POST | `/api/auth/oauth/approve` | Authorized | The user consents: issues the authorization code |
| GET | `/api/auth/oauth/connections` | Authorized | Connected apps of the user |
| DELETE | `/api/auth/oauth/connections/{familyId}` | Authorized | Disconnects an app (revokes its token family) |

## Key business rules

- **OTP-only login**: no passwords and no external providers. PATs and OAuth tokens only open `/api/mcp`, with the `mcp:read` scope.
- **Only hashes are stored** (SHA-256) of PATs, authorization codes and OAuth refresh tokens.
- **OAuth reuse detection**: reusing a code, or a refresh token more than 10 seconds after its rotation, revokes every token of that authorization.
- **Implicit user creation**: sending an OTP to a new email auto-creates the user.
- **Refresh token rotation**: using a refresh token revokes the old one and issues a new one. A revoked+replaced token presented again triggers `StolenRefreshTokenException` (400), but no session is revoked yet (`Doc/TechnicalDebt.md`).
- **Access tokens are NOT revocable**: they are short-lived (configurable via `Jwt:AccessTokenExpirationMinutes`) and left to expire.
- **JWT**: HMAC-SHA256 signed. Claims: `sub` (UserId), `email`.

## Email

The OTP is sent by SMTP with the `Smtp` settings: mailpit in development, Gmail with an app password in production (`.env.example` explains how to create it). Template in `Application/Commands/LoginOtp/SendOtpCode/OtpEmail.cs` (HTML + plain text).

## Database

- **Schema**: `auth` (PostgreSQL)
- **Tables**: `auth_Users`, `auth_DeviceTokens`, `auth_RefreshTokens`, `auth_OtpCodes`, `auth_PersonalAccessTokens`, `auth_OAuthClients`, `auth_OAuthAuthorizationCodes`, `auth_OAuthRefreshTokens`
- **Migrations**: FluentMigrator in `Infrastructure/Migrations/`

## Dependencies

- **Depends on**: `LightWeight.Shared` (building blocks)
- **Depended by**: UserProfile (consumes `UserCreatedIntegrationEvent`)

## Layer structure

```
auth/
├── Domain/              # Aggregates, Entities, Events, Repository interfaces, Service interfaces, Exceptions
├── Application/         # Commands and queries (OTP login, refresh, logout, PAT, OAuth), Event handlers
├── Infrastructure/      # EF Core + FluentMigrator persistence, TokenProvider, CodeHasher, EmailSender, PAT and OAuth token services
├── Api/                 # Minimal API endpoints + DTOs
└── testing/             # Unit tests for all entities and command handlers
```
