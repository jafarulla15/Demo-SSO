# Security Instructions

These rules are **mandatory**. A PR that breaks one is not merged. If a rule blocks a legitimate need,
open an ADR. Do not quietly work around it.

## 1. Secrets

- **Never** commit secrets: passwords, connection strings with credentials, PFX files, API keys, tokens.
  `.gitignore` blocks common file types, but you are still responsible.
- Local: `dotnet user-secrets` (per project) and `.env` (docker-compose only, git-ignored).
- Deployed: environment variables or a vault (Azure Key Vault, AWS Secrets Manager, Kubernetes secrets).
  ASP.NET Core maps `ConnectionStrings__EventsDb` → `ConnectionStrings:EventsDb`.
- `appsettings.json` contains **only non-secret defaults**. Values like `REPLACE_VIA_USER_SECRETS` are placeholders.
- `src/web/public/config.json` is **public**. Never put secrets in it.
- If a secret is committed: treat it as leaked. Rotate it first, then purge it from history.

## 2. Authentication & tokens

- Only the **Authorization Code + PKCE** flow, with **S256 only**; `plain` is removed from the server. Do not enable implicit,
  password (ROPC), or device flows without an ADR.
- Authorization-code replay is detected by OpenIddict and **revokes every token issued from that code**
  (verified by `tests/e2e/sso-smoke.mjs`).
- Access tokens are short-lived (15 min). Do not raise the lifetime to avoid fixing a refresh problem.
- The API validates `iss`, `aud`, `exp`, signature and `typ=at+jwt`. Never set `ValidateAudience/Issuer/Lifetime = false`.
- `RequireHttpsMetadata` stays `true` in every environment.
- The SPA stores tokens in `sessionStorage` (per tab, cleared on close). Do **not** switch to `localStorage`.
  The residual XSS risk is accepted for the MVP. Moving to a BFF (tokens server-side, cookie to the SPA) is
  the documented hardening path ([ADR-0002](adr/0002-spa-token-handling.md)).
- The HTTP interceptor sends the bearer token **only** to `apiBaseUrl`. Never attach it to other origins.
- Post-login redirects only accept in-app relative paths (`AuthService.consumeReturnUrl`) to prevent open redirects.

## 3. Authorization

- **Deny by default.** The API's fallback policy requires an authenticated user. `[AllowAnonymous]` needs
  a code-review justification (only health/docs endpoints today).
- Every controller/action declares a policy from `Policies` (never a raw string, never role checks inline).
- UI checks (`canWrite`) are UX only. **The server must enforce every rule.**
- When per-record ownership arrives, check it in the Application layer and return `404` (not `403`)
  for records the caller may not see.

## 4. Input handling

- Validate every request DTO with FluentValidation in the Application layer. The domain entity enforces
  invariants again (defence in depth).
- Lengths in validators match DB column lengths (`Event.TitleMaxLength` etc. are the single source).
- **No dynamic SQL, no string-built LINQ.** Grid sort/filter goes through `GridColumnMap<T>`, which
  maps client column ids to compile-time expressions and parameterises every value. Adding a column means adding it to the whitelist.
- `FromSqlRaw`/`ExecuteSqlRaw` with interpolated input is forbidden. Use `FromSql($"...")` (parameterised) if raw SQL is unavoidable.
- Request bodies are capped at 1 MB (Kestrel). Grid blocks are capped at 500 rows.

## 5. Output & XSS

- Angular templates escape by default. **Never** use `[innerHTML]`, `bypassSecurityTrust*`, or
  `ElementRef.nativeElement.innerHTML` with user data.
- AG Grid: **never** return HTML strings from `cellRenderer`. Use `valueFormatter` for text or an Angular
  component renderer (see `EventActionsCellComponent`).
- The API returns JSON only, with `Content-Security-Policy: default-src 'none'`.

## 6. Transport & headers

| Header | API | IdP | SPA host (nginx) |
|---|---|---|---|
| HSTS | ✔ (non-dev) | ✔ (non-dev) | ✔ |
| CSP | `default-src 'none'; frame-ancestors 'none'` | `frame-ancestors 'none'; form-action 'self' <clients>` | full policy, see `deploy/web/nginx.conf` |
| X-Content-Type-Options | nosniff | nosniff | nosniff |
| X-Frame-Options | DENY | DENY | DENY |
| Referrer-Policy | no-referrer | strict-origin-when-cross-origin | strict-origin-when-cross-origin |
| Server header | removed | removed | `server_tokens off` |

CORS: explicit origin list from config (`Cors:AllowedOrigins`, `Idp:CorsOrigins`). Never `AllowAnyOrigin`
together with credentials, and never `*` in production.

> IdP CSP hardening TODO: the default Identity UI uses inline/fallback scripts, so `script-src` is not
> restricted yet. Before go-live, scaffold the Identity pages you use
> (`dotnet aspnet-codegenerator identity`), self-host their assets, then add `default-src 'self'`.

## 7. Account security (IdP)

- Passwords: min 12 chars, upper/lower/digit, 4 unique chars; hashed with PBKDF2 by ASP.NET Core Identity.
- Lockout: 5 failed attempts → 15 min, also for new users.
- Email confirmation required (`RequireConfirmedAccount`). Without an `IEmailSender`, the default UI shows the
  confirmation link **on screen**, so anyone could confirm an address they do not own. The IdP therefore **refuses to
  start outside Development unless `Email:Smtp` is configured** (MailKit, STARTTLS). The on-screen link exists only in Development.
- Security stamp is re-validated every 5 minutes, so password changes and "sign out everywhere" take effect quickly.
- Enable 2FA (TOTP, built into Identity UI under *Manage account*) for all Admin users.

- External logins (Google/Microsoft): client secrets live only in user-secrets or a vault. An external login is
  auto-linked to an existing account **only** when the provider's email is trusted and the local email is confirmed
  ([AUTHENTICATION.md](AUTHENTICATION.md#account-rules-areasidentitypagesaccountexternallogincshtmlcs)).
  Never set `TrustEmail=true` for Microsoft multi-tenant (`common`/`organizations`).

## 8. Data protection

- Data Protection keys (cookie encryption) persist in the IdP database so all instances share them.
  In production also call `.ProtectKeysWithCertificate(...)` or use Azure Key Vault so they are encrypted at rest.
- Use TLS (`Encrypt=True`) for SQL connections; `TrustServerCertificate=True` is **development only**.
- Use a least-privilege SQL login per service: `db_datareader`/`db_datawriter` for runtime, a separate
  migration identity with DDL rights in the pipeline.

## 9. Logging

- Use structured logging (`logger.LogInformation("Event {EventId} updated", id)`), never string interpolation.
- **Never log** tokens, `Authorization` headers, passwords, connection strings, full request bodies or PII beyond user id.
- `EnableSensitiveDataLogging()` is **never** turned on (it logs SQL parameter values).
- Unexpected errors log the exception with `traceId`. The client gets only the `traceId`.

## 10. Dependencies

- NuGet versions live only in `Directory.Packages.props`. NuGet audit fails the build on moderate+ advisories.
- CI runs `dotnet list package --vulnerable` and `npm audit --omit=dev --audit-level=high`.
- Keep frameworks on supported versions: .NET 10 (LTS), Angular active/LTS, Node active LTS.
- Review Dependabot/Renovate PRs weekly.

## 11. Reporting a vulnerability

Do not open a public issue. Email the security contact in the team wiki with steps to reproduce.
