# Deployment & Production Checklist

## Topology

```
          https://events.company.com          https://id.company.com        https://api.company.com
 Users ──▶ static host / nginx (SPA) ──XHR──▶ IdP (2+ instances) ◀──JWKS── API (2+ instances)
                                               └──── SQL: EventManagementIdentity   └── SQL: EventManagement
```

- All three run behind TLS, terminated at a load balancer or ingress. The IdP and API then need
  `ForwardedHeaders__Enabled=true` plus `ForwardedHeaders__KnownNetworks__0=<proxy CIDR>` (or `KnownProxies`).
  Otherwise the IdP sees `http://` and publishes a wrong issuer and redirect URIs.

## Container images

Build all images from the **repository root**. Docker was not available on the authoring machine, so these
Dockerfiles have not been built yet. Build and run them once before relying on them.

```bash
docker build -f src/identity/EventManagement.Identity/Dockerfile -t eventmgmt-identity .
docker build -f src/api/EventManagement.Api/Dockerfile           -t eventmgmt-api .
docker build -f src/web/Dockerfile                               -t eventmgmt-web .
```

- .NET images run as the non-root `app` user on port 8080, with forwarded headers enabled.
  Probe `/health/live` (liveness) and `/health/ready` (readiness).
- Web image: unprivileged nginx on 8080 using `deploy/web/nginx.conf`. **Mount `config.json`** per environment
  at `/usr/share/nginx/html/config.json`.
- Never bake certificates, `.env`, or Development settings into images (`.dockerignore` excludes them).
- IdP and API are stateless (Data Protection keys live in the DB), so they scale horizontally.
- The SPA is static files. Build once and ship a per-environment `config.json`.

## Pipeline (per release)

1. CI green (build, tests, lint, audits, pending-migration check).
2. `dotnet publish -c Release` for the IdP and API. `npm run build` for the SPA.
3. **Database:** run idempotent migration scripts or bundles for both DBs with a migration identity
   ([EF_CORE_STANDARDS.md](standards/EF_CORE_STANDARDS.md#applying-migrations)).
4. Deploy the IdP, then the API, then the SPA. Smoke test `/health/ready` on the IdP and API.
5. Watch the error rate and logs for 30 minutes. Roll back by redeploying the previous artifacts. Migrations
   are forward-only, so destructive schema changes follow expand/contract.

## Configuration per environment

| Service | Setting | Production value |
|---|---|---|
| IdP | `ASPNETCORE_ENVIRONMENT` | `Production` |
| IdP | `ConnectionStrings__IdentityDb` | from vault, `Encrypt=True`, no `TrustServerCertificate` |
| IdP | `Idp__MigrateOnStartup` | `false` |
| IdP | `Idp__SigningCertificate__Path/Password`, `Idp__EncryptionCertificate__Path/Password` | mounted secret PFX + vault password |
| IdP | `Idp__Clients__0__RedirectUris__0` … | `https://events.company.com/auth/callback` |
| IdP | `Idp__CorsOrigins__0` | `https://events.company.com` |
| IdP | `Idp__DefaultRoles` | empty (read-only by default) |
| IdP | `Email__Smtp__Host`, `__Port` (587), `__UserName`, `__Password`, `__FromAddress` | **required**; the IdP will not start without them |
| IdP + API | `ForwardedHeaders__Enabled`, `ForwardedHeaders__KnownNetworks__0` | `true`, proxy subnet |
| IdP | `Idp__BootstrapAdminEmails__0` | first administrator |
| API | `ConnectionStrings__EventsDb` | from vault |
| API | `Auth__Authority` | `https://id.company.com/` |
| API | `Cors__AllowedOrigins__0` | `https://events.company.com` |
| API | `Database__MigrateOnStartup` | `false` |
| SPA | `config.json` | `apiBaseUrl`, `auth.issuer` for the environment |

## Go-live checklist

**Security**
- [ ] `Email:Smtp` configured and a confirmation email actually received (the IdP refuses to start without it)
- [ ] `tests/e2e/sso-smoke.mjs` passes against the staging environment (in a Development-configured copy)
- [ ] Production signing/encryption certificates installed; rotation date recorded
- [ ] Data Protection keys encrypted at rest (`ProtectKeysWith…`)
- [ ] Identity UI pages scaffolded and IdP CSP tightened ([SECURITY.md §6](SECURITY.md#6-transport--headers))
- [ ] SPA served with the CSP/HSTS headers from `deploy/web/nginx.conf` (origins replaced)
- [ ] Least-privilege SQL logins (runtime vs migration)
- [ ] 2FA enabled for all Admin accounts
- [ ] Dependency audits clean (NuGet + npm)
- [ ] Penetration test / security review of the auth flow

**Operations**
- [ ] Serilog sink to central logging (Seq / Application Insights / ELK) with retention policy
- [ ] Alerts on 5xx rate, p95 latency, `/health/ready` failures, failed logins/lockouts
- [ ] Automated SQL backups + tested restore (point-in-time)
- [ ] Rate limits tuned to observed traffic
- [ ] Runbook: how to revoke a user's sessions (lock the account; refresh tokens stop within one access-token lifetime)
