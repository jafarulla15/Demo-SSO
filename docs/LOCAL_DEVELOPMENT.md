# Local Development

## Prerequisites

| Tool | Version | Notes |
|---|---|---|
| .NET SDK | 10.0.1xx+ | pinned by `global.json` (roll-forward to latest feature band) |
| Node.js | 24 LTS | pinned for `src/web` via the `volta` key in `package.json`. With [Volta](https://volta.sh) installed this is automatic |
| SQL Server | 2019+ | Docker (below) **or** LocalDB / a local instance |
| Browser | Chrome/Edge | for Karma tests (headless) |

## Ports

| Service | URL |
|---|---|
| Identity Provider | https://localhost:5001 |
| Events API | https://localhost:5101 (Scalar UI: `/scalar`) |
| Angular app (Event Management) | http://localhost:4200 |
| SSO Test Site (second client) | http://localhost:4300 |

## One-time setup

```bash
# 1. Trust the ASP.NET Core dev HTTPS certificate
dotnet dev-certs https --trust

# 2. Start SQL Server (or skip and use LocalDB, see below)
cp .env.example .env            # set MSSQL_SA_PASSWORD
docker compose up -d

# 3. Connection strings as user-secrets (never in appsettings)
dotnet user-secrets set "ConnectionStrings:IdentityDb" \
  "Server=localhost,1433;Database=EventManagementIdentity;User Id=sa;Password=<pwd>;TrustServerCertificate=True;Encrypt=True" \
  --project src/identity/EventManagement.Identity
dotnet user-secrets set "ConnectionStrings:EventsDb" \
  "Server=localhost,1433;Database=EventManagement;User Id=sa;Password=<pwd>;TrustServerCertificate=True;Encrypt=True" \
  --project src/api/EventManagement.Api

# 4. Tools and packages
dotnet tool restore
dotnet restore EventManagement.slnx
cd src/web && npm ci && cd ../..
```

**LocalDB alternative (Windows):** use
`Server=(localdb)\MSSQLLocalDB;Database=EventManagement;Trusted_Connection=True;TrustServerCertificate=True`
(and `EventManagementIdentity` for the IdP).

## Run

**Windows, one command:** `powershell -ExecutionPolicy Bypass -File scripts/start-dev.ps1` opens each service in its own
window, waits until all four respond, then opens the SSO Test Site. Close a window to stop that service.

**Or four terminals:**

```bash
dotnet run --project src/identity/EventManagement.Identity --launch-profile https
dotnet run --project src/api/EventManagement.Api --launch-profile https
cd src/web && npm start            # http://localhost:4200
cd src/sso-test-web && npm start   # http://localhost:4300  (optional: SSO test site)
```

**Google / Microsoft sign-in (optional):** set the provider client IDs and secrets with user-secrets
([AUTHENTICATION.md → External identity providers](AUTHENTICATION.md#external-identity-providers-google-microsoft)).
Without them, the login page offers only email + password.

In Development both services **create and migrate their databases on startup**. The IdP seeds the
`Admin`/`EventManager` roles, the `events.api` scope and the `events-spa` client. The API seeds **1,000 sample
events** (`Database:SeedSampleData`, only when the table is empty) so the infinite-scroll grid has data.

## First sign-in

1. Open http://localhost:4200 → you are redirected to the IdP.
2. **Register** a new account. There is no email sender in Development, so the confirmation page shows a
   *"Click here to confirm your account"* link. Click it, then log in.
3. In Development every new user gets `EventManager` (`Idp:DefaultRoles`), so you can create, edit and delete events.
   To test the read-only experience, remove the role from `AspNetUserRoles` or set `DefaultRoles` to `[]`.

## Everyday commands

| Task | Command |
|---|---|
| Build everything (.NET) | `dotnet build EventManagement.slnx` |
| .NET tests | `dotnet test EventManagement.slnx` |
| API integration tests (real SQL) | set `EVENTMGMT_TEST_SQL`, see [TESTING.md](TESTING.md#running) |
| SSO end-to-end smoke test | [tests/e2e/README.md](../tests/e2e/README.md) |
| Angular dev server | `cd src/web && npm start` |
| Angular lint / tests / build | `npm run lint` · `npm run test:ci` · `npm run build` |
| Add a migration | see [EF_CORE_STANDARDS.md](standards/EF_CORE_STANDARDS.md#migrations) |
| Reset local DBs | `docker compose down -v && docker compose up -d` |

## Troubleshooting

| Symptom | Cause / fix |
|---|---|
| SPA loops between app and IdP | `config.json` `auth.issuer` must be exactly `https://localhost:5001/` (trailing slash) |
| `invalid_request: redirect_uri` | Redirect URI not in `Idp:Clients[].RedirectUris` for `events-spa` |
| API returns 401 with a valid login | API `Auth:Authority` differs from the issuer, or the dev cert is not trusted (`dotnet dev-certs https --trust`) |
| CORS error on `/connect/token` | Add the SPA origin to `Idp:CorsOrigins` |
| CORS error on the API | Add the SPA origin to `Cors:AllowedOrigins` |
| `Connection string 'EventsDb' is not configured` | Run the user-secrets step |
| Identity pages return 500 mentioning `_LoginPartial` | `Pages/Shared/_LoginPartial.cshtml` was removed; the default Identity UI layout requires it |
| Grid shows a 400 | The column is not whitelisted in `EventService.Columns`, see [AG_GRID_GUIDELINES.md](standards/AG_GRID_GUIDELINES.md) |
