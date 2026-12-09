# Authentication & Authorization (SSO)

## Choices

| Topic | Decision |
|---|---|
| Identity store | ASP.NET Core Identity (users, password hashes, lockout, email confirmation) |
| Protocol server | **OpenIddict 7** (Apache-2.0, free for commercial use). See [ADR-0001](adr/0001-openiddict-as-identity-provider.md) |
| SPA flow | **Authorization Code + PKCE (S256 only)** (public client, no secret). Implicit and ROPC are disabled. |
| Token renewal | Refresh tokens (`offline_access`), rolling; no hidden-iframe silent renew |
| Access token | Signed JWT, `typ=at+jwt`, `aud=events-api`, 15 min lifetime |
| API validation | Standard `JwtBearer` middleware with keys from the IdP's discovery document |
| SSO session | IdP cookie `__Host-EventMgmt.Idp` (HttpOnly, Secure, SameSite=Lax, 8 h sliding) |

## Sign-in sequence

```
SPA                         IdP                                    API
 │ (no token) authGuard      │                                      │
 │── GET /connect/authorize ─▶ (client_id, redirect_uri, scope,     │
 │      code_challenge, state)  no cookie → 302 /Identity/Account/Login
 │                            │ user logs in (or registers + confirms)
 │◀─ 302 /auth/callback?code ─│                                      │
 │── POST /connect/token ────▶│ (code + code_verifier) — CORS        │
 │◀─ access_token, id_token, refresh_token                           │
 │── GET /api/v1/... Authorization: Bearer <access_token> ──────────▶│ validate sig/iss/aud/exp/typ
 │◀───────────────────────────────────────────────────────── 200 ────│ policy: scope + role
```

Because the IdP keeps its own cookie, a second app registered with the same IdP signs in
**without** a password prompt — that is the SSO.

Sign-out (`AuthService.logout()`) clears tokens and calls `/connect/logout`, which ends the IdP
session and redirects to a registered `post_logout_redirect_uri`.

## Scopes, resources, claims

| Scope | Gives |
|---|---|
| `openid` | `sub` |
| `profile` | `name`, `preferred_username` in the ID token |
| `email` | `email` in the ID token |
| `roles` | `role` in the ID token (access token always carries roles) |
| `offline_access` | refresh token |
| `events.api` | access token audience `events-api` |

Claim destinations are decided in `AuthorizationController.GetDestinations`. The security stamp never
leaves the IdP.

## Roles and policies

| Role | Meaning |
|---|---|
| `Admin` | Full access. Granted to emails in `Idp:BootstrapAdminEmails` on registration. |
| `EventManager` | Create/edit/delete events. Granted on registration via `Idp:DefaultRoles` (Development only by default). |
| *(none)* | Signed-in, read-only. |

| API policy | Requirement | Used by |
|---|---|---|
| *fallback* | authenticated | every endpoint unless `[AllowAnonymous]` |
| `events.read` | scope `events.api` | `GET`, `POST /search` |
| `events.write` | scope `events.api` **and** role `Admin` or `EventManager` | `POST`, `PUT`, `DELETE` |

The SPA hides buttons with `AuthService.canWrite()`, **but this is cosmetic**. The API is the
enforcement point.

Role changes take effect at the next token refresh (≤ 15 min) because `/connect/token` rebuilds claims
from the database on every refresh. Locked-out/deleted users are refused at refresh time.

## Configuration

IdP (`src/identity/.../appsettings*.json`, section `Idp`):

```jsonc
{
  "DefaultRoles": [],                          // prod: empty → new users are read-only
  "BootstrapAdminEmails": ["ops@company.com"], // first admin; no passwords in config
  "CorsOrigins": ["https://events.company.com"],
  "AccessTokenLifetimeMinutes": 15,
  "RefreshTokenLifetimeHours": 8,
  "SigningCertificate":    { "Path": "/run/secrets/idp-signing.pfx",    "Password": "<secret store>" },
  "EncryptionCertificate": { "Path": "/run/secrets/idp-encryption.pfx", "Password": "<secret store>" },
  "ApiScopes": [ { "Name": "events.api", "Resources": ["events-api"] } ],
  "Clients": [ { "ClientId": "events-spa", "RedirectUris": [...], "PostLogoutRedirectUris": [...], "ApiScopes": ["events.api"] } ]
}
```

`IdentitySeeder` creates or updates roles, scopes and clients from this section on every start, so the config file is the
source of truth.

API (`Auth` section): `Authority` (IdP URL with trailing `/`), `Audience` (`events-api`),
`RequiredScope` (`events.api`).

SPA (`public/config.json`): `auth.issuer` **must equal the IdP issuer exactly**, including the trailing slash.

## External identity providers (Google, Microsoft)

Users can sign in with a local password **or** with Google / Microsoft. The IdP stays the single token
issuer: apps never talk to Google or Microsoft directly, so every client gets external sign-in and SSO with no code changes.

```
SPA → IdP /connect/authorize → IdP login page → [Sign in with Google] → accounts.google.com
    → IdP /signin-google → ExternalLogin page (account rules) → IdP session cookie → code → SPA
```

A provider is enabled only when its ClientId **and** ClientSecret are configured. The login page then shows its button.

### Account rules (`Areas/Identity/Pages/Account/ExternalLogin.cshtml.cs`)

| Situation | Result |
|---|---|
| External login already linked | Sign in (lockout still applies) |
| Email not known | Create the account automatically. Email is confirmed only if the provider's email is **trusted**; otherwise a confirmation email is sent |
| Email belongs to a local account | Link **only if** the provider email is trusted **and** the local account's email is confirmed; otherwise refuse and tell the user to sign in with their password and link the provider under *Manage account → External logins* |

Trust (`TrustEmail`): **Google = true** (and the `email_verified` claim must be `true`). **Microsoft = false**
by default, because work/school tenants can assert unverified emails. Set it to `true` only together with
`TenantId = consumers` or your own single tenant. These rules prevent account takeover via unverified emails.

### Setup: Google

1. Google Cloud Console → *APIs & Services* → *Credentials* → **Create OAuth client ID** → *Web application*.
2. Authorized redirect URI: `https://localhost:5001/signin-google` (production: `https://id.company.com/signin-google`).
3. Store the credentials (never in appsettings):
   ```bash
   dotnet user-secrets set "Authentication:Google:ClientId"     "<id>.apps.googleusercontent.com" --project src/identity/EventManagement.Identity
   dotnet user-secrets set "Authentication:Google:ClientSecret" "<secret>"                       --project src/identity/EventManagement.Identity
   ```

### Setup: Microsoft

1. Microsoft Entra admin center → *App registrations* → **New registration**.
   Supported account types: *personal Microsoft accounts* (→ `TenantId=consumers`) or as required.
2. Redirect URI (platform *Web*): `https://localhost:5001/signin-microsoft`.
3. *Certificates & secrets* → new client secret. Then:
   ```bash
   dotnet user-secrets set "Authentication:Microsoft:ClientId"     "<application (client) id>" --project src/identity/EventManagement.Identity
   dotnet user-secrets set "Authentication:Microsoft:ClientSecret" "<secret value>"            --project src/identity/EventManagement.Identity
   dotnet user-secrets set "Authentication:Microsoft:TenantId"     "consumers"                 --project src/identity/EventManagement.Identity
   ```

Restart the IdP after setting secrets. The IdP's CSP `form-action` automatically includes the enabled providers' origins.

## SSO test site

`src/sso-test-web` (http://localhost:4300) is a second, independent client (`sso-test-spa`) used to prove
SSO. It has public content, private content behind sign-in, a profile/claims viewer, an API call, and buttons for
`prompt=none` (silent SSO check), `prompt=login` (force credentials), local sign-out and global sign-out.
Its test steps are on its home page. `tests/e2e/sso-smoke.mjs` automates the same checks.

## Adding a new client application

1. Add an entry under `Idp:Clients` (unique `ClientId`, exact redirect URIs, which `ApiScopes`).
2. Add its origin to `Idp:CorsOrigins` if it calls the token endpoint from a browser.
3. Restart the IdP → the seeder registers it.
4. In the app, use any certified OIDC client library with Authorization Code + PKCE.

Confidential (server-side) clients need a `ClientSecret` and `ClientType = Confidential`. Extend
`ClientOptions` + `IdentitySeeder` when the first one is needed.

## Adding a new protected API

1. Add an `ApiScopes` entry with a new resource name (audience).
2. Copy `Security/AuthenticationExtensions.cs` from `EventManagement.Api` and set `Audience`/`RequiredScope`.
3. Grant the scope to the clients that need it.

## Signing keys

- **Development:** OpenIddict development certificates, created automatically in the current user's
  certificate store.
- **Production:** two PFX files (signing + encryption), RSA 2048+ or ECDSA P-256, loaded from a mounted secret path.
  Rotate them yearly: add the new cert alongside the old one (OpenIddict publishes both in JWKS), wait
  longer than the longest token lifetime, then remove the old one.
