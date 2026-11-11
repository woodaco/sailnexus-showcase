# Auth & Security

Every authenticated path in SailNexus flows through this surface. JWT
issuance, MFA, refresh-token rotation, service-to-service HMAC
signing, role/policy gating, CSRF, and secrets handling.

For where the *files* live: bottom of this doc + [FEATURE_MAP.md](./FEATURE_MAP.md#auth--users).
For secrets `.env` mapping: [SECRETS.md](./SECRETS.md).

## End-to-end login flow

```
POST /api/auth/login (email, password)
    │
    ├─ MFA disabled        → return access + refresh JWT (full claims)
    │
    └─ MFA enabled
        ├─ trusted_device cookie valid → return full JWT (skip MFA)
        └─ no trusted device           → return MFA-pending JWT (5 min, no roles)
                ↓
           POST /api/mfa/validate (TOTP code) or
           POST /api/mfa/validate-recovery (recovery code)
                ↓
           return access + refresh JWT (full claims)
           optionally set trusted_device cookie (30 days)
```

Every branch after the first factor is decided by one `ISignInPolicy`
(`Services/Users/SignInPolicy.cs`, S14): disabled → refused; MFA enrolled
(the enabled `MfaSetup` row) → MFA-pending unless a valid trusted-device
cookie for that user is present; admin-required MFA with nothing enrolled →
`MFA_SETUP_REQUIRED`; otherwise a session. Password login and OAuth sign-in
both call it, so no sign-in route skips the second factor. JwtBearer's
`OnTokenValidated` refuses MFA-pending tokens (`token_type=mfa`) — they only
travel in the `X-MFA-Token` header to `/api/mfa/validate*`.

`POST /api/auth/refresh-token` rotates both tokens (old refresh
revoked).

### Account state — one truth (S20)

`IAccountAccessPolicy` (`Services/Users/AccountAccessPolicy.cs`) is the only
answer to "may this account have a session". It reads the `ApplicationUser`
row: `IsDeleted` → refused, `IsActive = false` → refused, an Identity lockout
in force → refused for a NEW session only (a failed-attempt lockout must not
let a password guesser sign the owner out; an admin lock also sets
`IsActive = false`, so it does end sessions). The domain `User.IsActive` is a
display mirror and decides nothing.

- Asked by password login (before the password check), OAuth sign-in (both
  through `ISignInPolicy`), MFA completion (`/api/mfa/validate*`, 403),
  dev-session (403), refresh (`ACCOUNT_DISABLED`, and the rotated session is
  revoked), and `OnTokenValidated` on every request (by id, cached 60 s per
  process). `AuthTokenIssuer` refuses to mint for a disabled or deleted
  account as a backstop. Public voyage share links of an inactive owner are 404.
- Self-delete (`DELETE /api/auth/account`) sets `ApplicationUser.IsActive =
  false` (the row stays, so the email stays taken and an admin can restore it).
- Admin lock (`POST /api/user/{id}/lock`), disable (`PUT /api/user/{id}` with
  `isActive: false`), delete (`DELETE /api/user/{id}`) and bulk delete all end
  access through `RevokeAccessAsync`: every session (row, family, `sid`), a
  per-user cutoff one second before now for `sid`-less tokens, and the cached
  state. Both deletes are the audited soft delete
  `IUserAdminService.SoftDeleteUserAsync` (`AdminUserSoftDelete` audit row);
  there is no hard-delete path. Unlock / re-enable drops the cached state so a
  new sign-in works at once; the ended sessions stay ended.

### Sessions (S18)

Every sign-in (`IAuthTokenIssuer`: password, trusted device, MFA, OAuth,
dev-session) is one session: a new refresh-token family, an access token
whose `sid` claim is that family id, and a `UserSessions` row linked to it
(`RefreshTokenFamilyId`, plus the `sn_session_id` cookie). Refresh keeps the
family, so refreshed access tokens keep the `sid`. `OnTokenValidated` rejects
a token whose `sid` is in the revoked-session store (`IJwtRevocationStore`,
Redis, TTL = longest access-token lifetime + clock skew); the per-user
`iat` cutoff is still checked too.

- `POST /api/auth/logout` ends the caller's session only: its family and its
  `sid`. Other devices stay signed in. A token with no `sid` (minted before
  S18) revokes nothing server-side.
- `DELETE /api/auth/sessions/{id}` revokes that row's family and `sid` (the
  device's access token is 401, its refresh fails). Another user's id or an
  unknown id is HTTP 404.
- `DELETE /api/auth/sessions` and `POST /api/auth/revoke-other-sessions`
  (the settings page's "Sign out other sessions") end every session but the
  caller's: every other row, and every other live refresh family even without
  a row, each with its `sid`. A token another device mints after the caller's
  dies too, by its revoked `sid` (S19 / FIND-079). A per-user cutoff one
  second before the caller's own `iat` is also set: it is the only thing that
  reaches a `sid`-less (pre-S18) access token on another device, and it can
  never catch the caller's current or later tokens. When the caller is itself
  `sid`-less with no linked row, its own family cannot be named, so only
  refresh families whose live token predates that cutoff are swept (a legacy
  session refreshed after the caller's token survives until the caller
  refreshes into a `sid`-bearing token). The caller's own tokens keep
  working, so nothing is returned to store (FIND-078).
- `POST /api/auth/change-password` ends every session, the caller's too, then
  starts the caller a new one (same remember-me lifetime as the caller's
  token) and returns its pair as `SessionTokensDto` (`token`,
  `refreshToken`). The SPA stores it through `authStore.applySessionTokens`,
  the one token write (refresh uses it too). A per-user cutoff one second
  before the current second also kills `sid`-less (pre-S18) access tokens
  without catching the new one (S19 / FIND-078).

## JWT tokens

`Services/Users/JwtTokenService.cs`.

### Two flavors

| Type | TTL | Claims |
|---|---|---|
| **Access** | 15 min (`Jwt:ExpiryMinutes`) | `sub`, `user_id`, `email`, `roles[]`, `email_verified`, `account_active`, `ip_address` (hash), `user_agent_hash` |
| **MFA-pending** | 5 min | `sub`, `email`, `mfa_pending=true`, `token_type=mfa`. **No roles** — only `/api/mfa/validate*` accepts it. |

### Signing

- HS256.
- Key from `Jwt:Key` config (env `JWT_SECRET_KEY` or
  user-secrets). **≥32 UTF-8 chars** — validated at startup in
  `JwtConfigurationValidator`.
- Issuer + audience from `Jwt:Issuer` / `Jwt:Audience`.
- Standard validation parameters in
  `Extensions/AuthenticationServiceCollectionExtensions.cs`.

### Refresh tokens

- 64 random bytes, base64-encoded
  (`JwtTokenService.RefreshTokenByteLength = 64`).
- Stored **plaintext** on `ApplicationUser.RefreshToken` with
  `RefreshTokenExpiryTime` = 7 days.
- Rotated on every `/refresh-token` call (old token unusable).
- Cleared on logout / password change / MFA disable.

### Token transport (frontend)

- Stored in `localStorage` (`LocalStorageKeys.AuthToken`).
- Mirrored to a non-HttpOnly cookie `auth_token` (max-age 24h) so
  SSR layouts can read it during the SvelteKit `load` phase.
- Sent in `Authorization: Bearer <token>` on every request via
  `frontend/src/lib/services/apiService.ts`.

## MFA (TOTP + recovery codes)

`Services/Users/MfaService.cs` + `Controllers/Users/MfaController.cs`.

### Setup → enable → use

```
GET  /api/mfa/setup            → { qrCodeUri, manualEntryKey }       (secret stored encrypted, not yet active)
POST /api/mfa/enable           → { totpCode } → { recoveryCodes[10] }  (returned ONCE, must store now)
POST /api/mfa/validate         → { totpCode } → access + refresh JWT  (login path)
POST /api/mfa/validate-recovery → { recoveryCode } → tokens            (one-time use; consumed)
POST /api/mfa/recovery-codes   → regenerate (invalidates old set)
POST /api/mfa/disable          → totp or recovery code
```

### TOTP details

- Library: `OtpNet` (RFC 6238).
- 30s window, 6-digit codes, ±1 step (30s) drift tolerance.
- Secret encrypted at rest via `IDataProtector` (ASP.NET Core
  Data Protection API).

### Recovery codes

- 10 generated on enable.
- Hashed with salt (ASP.NET Identity password hasher) — stored
  hashed; one-time-use; consumed atomically on successful validate.
- Regenerable; regenerating invalidates the entire previous set.

### Lockout

Shared counter across `/validate` and `/validate-recovery` (prevents
alternation attacks):

- 5 failed attempts in a rolling 15-min window → 15-min lockout.
- Counter in Redis keyed by user id.
- Locked response: HTTP **423 Locked** with `Retry-After` header.

### Trusted devices

`POST /api/mfa/validate` accepts an optional `rememberDevice=true`.
On success the server issues a `trusted_device` cookie:

| Attribute | Value |
|---|---|
| Lifetime | 30 days |
| `HttpOnly` | true |
| `Secure` | true (`SameAsRequest` in Testing) |
| `SameSite` | Lax |
| Path | `/` |
| Storage | hashed server-side via `ITrustedDeviceService` |

`GET /api/mfa/trusted-devices` lists; `DELETE
/api/mfa/trusted-devices/{id}` or `…/trusted-devices` revoke one or
all. Pro and Admin login both honor the cookie identically.

## CSRF

Stateful endpoints (state-changing methods without a Bearer token —
i.e. cookie-only callers) require CSRF.

- `GET /api/auth/csrf-token` returns `{ token, headerName:
  "X-XSRF-TOKEN", cookieName: "XSRF-TOKEN" }` and sets the cookie.
- The cookie is non-HttpOnly so the SPA can read + echo it.
- `CsrfProtectionMiddleware` validates header == cookie for
  POST/PUT/PATCH/DELETE when no `Authorization: Bearer …` header is
  present.

The SPA fetches the token lazily on first state-changing request
and caches it for the session.

**Rule** (from repo memory): never exempt endpoints to bypass CSRF
or auth gates. Fix the missing token fetch/send in the SPA.
Production has the same bug.

## Service-to-service: HMAC + API key

`.NET → Python` requests carry **both** an API key (per request) and
an HMAC signature (on signed paths).

### `.NET` side (sender)

`Services/Scrapers/PythonScraperAuthHandler.cs`:

- Every request → `X-API-Key: <PythonScraperService:ApiKey>`.
- Signed paths (`/api/v1/scrape/start`, `/api/v1/scrape/stop`,
  `/api/v1/workers/*`) additionally:
  - `X-Timestamp: <unix-seconds>`
  - `X-Signature: <base64(HMACSHA256(secret, METHOD\nPATH\nTIMESTAMP\nBODY))>`
- Signing secret: `PythonScraperService:SigningSecret`
  (env `PYTHON_SCRAPER_SIGNING_SECRET` /
  `REQUEST_SIGNING_SECRET`).

### Python side (verifier)

`scraper_service/middleware/auth.py`:

- `APIKeyAuthMiddleware` — `hmac.compare_digest` on `X-API-Key`.
- `SignedRequestMiddleware` — verifies `X-Signature` and rejects
  `|timestamp - now| ≥ 300s` (replay window 5 min).
- Public endpoints (no auth): `/health`, `/api/v1/health`,
  `/docs`, `/redoc`, `/openapi.json` (docs only in non-prod).

### `Python → .NET` direction

The narrow lifecycle endpoints at `/api/scrapers/lifecycle/*`
(see [INTEGRATION_PATTERNS.md](./INTEGRATION_PATTERNS.md)) use the
**same API key** in `X-API-Key`. Validated by the
`ApiKeyScheme` authentication handler — see
`Controllers/Notifications/...` for the policy attribute pattern:

```csharp
[Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
```

Everything else from Python to .NET flows over Redis Streams and
needs no per-request auth — Redis itself is password-gated by
`REDIS_PASSWORD`.

## OAuth sign-in

`GET /api/auth/oauth/{provider}/signin` resolves the user (existing provider
login → email match → new account), then applies the same `ISignInPolicy` as
password login (S14 / FIND-081). An MFA user gets no session: the one-time
code exchanges (`POST /api/auth/oauth/exchange`) to
`{ requiresMfa: true, mfaToken, email }` and the SPA callback page hands that
to the MFA page, exactly like a password login's MFA-pending response.

Email-match auto-linking (FIND-089) attaches the provider login only when the
local account's email is confirmed, the account is active, and it is not
MFA-protected (an MFA account is never altered before its second factor).
Otherwise nothing is written to `AspNetUserLogins` and the SPA receives
`#error=ACCOUNT_EXISTS_SIGN_IN_TO_LINK`: sign in, then link from settings.
An account that owes MFA setup (admin-required, nothing enrolled) is not
linked either; the callback returns `#error=MFA_SETUP_REQUIRED`.

## OAuth account linking

Linking Google/Apple to an existing account (settings → connected accounts)
is a two-leg round trip, and the account to link is decided only by
server-side state (S13 / FIND-069):

1. `GET /api/auth/oauth/{provider}/link-challenge` — `[Authorize]` (the SPA's
   full-page navigation authenticates through the `auth_token` cookie mirror,
   see `JwtRequestTokenResolver`). `IOAuthLinkStateStore` mints a state
   `{userId, provider}` (Redis, data-protected value keyed by the nonce hash,
   10-minute TTL). The nonce rides in `AuthenticationProperties.Items`
   (inside the provider handler's protected `state`); a browser binding goes
   into the HttpOnly, SameSite=Lax `sn_oauth_link` cookie
   (path `/api/auth/oauth`). The callback URL carries no user id.
2. `GET /api/auth/oauth/{provider}/link-callback` — `[AllowAnonymous]` only
   because it is the provider's redirect target. It consumes the state exactly
   once (atomic claim; any presentation burns it), requires the matching
   provider and browser binding, refuses a signed-in caller who is not the
   state's user, and links through `IOAuthSignInService.LinkFromConsumedStateAsync`,
   which accepts only a consumed `OAuthLinkState`. A query `userId` is ignored.
   Failures redirect to the SPA callback with `#error=link_state_invalid&flow=link`.

## Roles, policies, tier gating

### Roles (`Constants/RoleNames.cs`)

`Admin`, `SuperAdmin`, `Moderator`, `Support`, `Pro`, `User`. Plus
pre-composed string constants for attributes: `AdminOrSuperAdmin`,
`ProAdminOrSuperAdmin`, etc.

### Policies (`Constants/PolicyNames.cs`)

- `AdminAccess` — any admin role.
- `SuperAdminAccess` — `SuperAdmin` only.
- `ScraperManagement` — scrapers admin surface.
- `ApiKeyScheme` — accepts `X-API-Key` instead of Bearer.

Used as:

```csharp
[Authorize(Policy = PolicyNames.AdminAccess)]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
```

### Role hierarchy (`Services/Users/RoleHierarchyGuard.cs`)

Role gates answer "is the caller an operator"; `IRoleHierarchyGuard` answers
"may this operator do this to that account". Every user-admin write
(`UserRolesController`, `UserController` create/update/delete,
`UserBulkController`, `UserMfaController`) asks it first:

- Only a SuperAdmin grants or revokes `Admin`/`SuperAdmin` (including at
  account creation). Role names are compared by the key Identity's
  `ILookupNormalizer` derives (`Normalize().ToUpperInvariant()`), the same
  key `RoleExistsAsync`/`AddToRoleAsync` resolve, so Unicode spellings such
  as `ſuperAdmin` (U+017F) are recognised as `SuperAdmin`. The raw posted
  string is keyed untrimmed, exactly as the controllers hand it to Identity.
- Only a SuperAdmin changes a SuperAdmin account at all: roles, profile or
  email, password reset or reset email, lock/unlock, delete, 2FA.
- Nobody adds a role to their own account (SuperAdmins included).
- A denial is HTTP 403 with error code `ROLE_HIERARCHY` and a
  `RoleHierarchyDenied` row in the admin audit log; bulk delete skips the
  refused rows and reports them.

Hangfire job writes (`/api/admin/system-jobs` trigger, retry, delete) are
`AdminOrSuperAdmin`; Moderators keep read access to the summary.

### Pro tier

Pro-only features check at the **service / controller** layer (not via
a policy attribute). The `Pro` role flag drives the gating, and
`ProSubscriptionDeactivationJob` (Hangfire, hourly at :15)
deactivates Pro-only alert subscriptions when the user's plan lapses
(see [ALERTS_NOTIFICATIONS.md](./ALERTS_NOTIFICATIONS.md)).

## Secrets

`Infrastructure/SecretsConfiguration.cs` resolves config keys with
this precedence:

1. **Process environment variables** (CI, K8s, Docker env)
2. Derived/computed keys (only when not set above)
3. **`.env` file** — canonical, gitignored
4. **`dotnet user-secrets`** — dev fallback; disable with
   `SAILNEXUS_DISABLE_USER_SECRETS=true`
5. `appsettings.json` — committed defaults (no secrets here)

| Config key | Env var | Purpose |
|---|---|---|
| `Jwt:Key` | `JWT_SECRET_KEY` | JWT HS256 signing (≥32 chars) |
| `PythonScraperService:ApiKey` | `PYTHON_SCRAPER_API_KEY` | service-to-service API key |
| `PythonScraperService:SigningSecret` | `PYTHON_SCRAPER_SIGNING_SECRET` / `REQUEST_SIGNING_SECRET` | HMAC signing |
| `WebPush:VapidPublicKey` / `VapidPrivateKey` | `VAPID_PUBLIC_KEY` / `VAPID_PRIVATE_KEY` | Web Push (see [ALERTS_NOTIFICATIONS.md](./ALERTS_NOTIFICATIONS.md)) |
| `SendGrid:ApiKey` | `SENDGRID_API_KEY` | email channel |
| `Stripe:SecretKey` / `Stripe:WebhookSecret` | `STRIPE_SECRET_KEY` / `STRIPE_WEBHOOK_SECRET` | billing |
| `ImageStorage:AWS:*` | `AWS_ACCESS_KEY_ID` / `AWS_SECRET_ACCESS_KEY` | S3 image storage |
| `Redis:Password` | `REDIS_PASSWORD` | Redis auth |
| `ConnectionStrings:*` | — | SQL Server connection strings |

`SecurityServiceCollectionExtensions.cs` configures
`IDataProtector` with a persistent key directory (env
`DATAPROTECTION_KEYS_PATH`, mounted into the backend container so
keys survive restarts).

## Hardening rules (from repo memory)

- **Never exempt endpoints** to bypass CSRF/auth gates — fix the
  SPA's missing token instead. Production has the same bug.
- **Fixing an auth bypass means `[Authorize]`, never
  `[AllowAnonymous]`** to "preserve current behavior." Writes
  always require auth; only pure reads may be explicitly
  `[AllowAnonymous]`.
- **Never log secrets**. `LlmRequestLogController` already redacts
  any value that looks like an API key. New logging should follow
  the same pattern (`SecretRedactionMiddleware`).
- **Backend container mounts `/var/run/docker.sock`** so
  `ManagedLlmOrchestrator` can spawn llama-server siblings. An RCE
  in the backend would let an attacker create arbitrary
  root-equivalent containers on the host. Do not expose the
  backend on the LAN; do not accept untrusted input into the
  managed-LLM admin endpoints. See CLAUDE.md security section.

## File map

| Concern | Path |
|---|---|
| Auth controller | `Controllers/Users/Auth/AuthController.*.cs` |
| MFA controller | `Controllers/Users/MfaController.cs` |
| JWT service | `Services/Users/JwtTokenService.cs` |
| MFA service | `Services/Users/MfaService.cs` |
| Trusted devices | `Services/Users/TrustedDeviceService.cs` |
| Account state (S20) | `Services/Users/AccountAccessPolicy.cs` |
| HMAC sender | `Services/Scrapers/PythonScraperAuthHandler.cs` |
| HMAC verifier (Py) | `scraper_service/middleware/auth.py` |
| CSRF middleware | `Middleware/CsrfProtectionMiddleware.cs` |
| Roles | `Constants/RoleNames.cs` |
| Policies | `Constants/PolicyNames.cs` |
| DI wiring | `Extensions/AuthenticationServiceCollectionExtensions.cs`, `Extensions/SecurityServiceCollectionExtensions.cs` |
| Secrets config | `Infrastructure/SecretsConfiguration.cs` |
| Frontend API client | `frontend/src/lib/services/apiService.ts` |
| Frontend auth store | `frontend/src/lib/stores/authStore.svelte.ts` |
| MFA store | `frontend/src/lib/stores/mfaStore.svelte.ts` |
