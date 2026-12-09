# Event Management

Production-grade MVP for managing events: list with infinite scroll, search, sort and filter, plus
create, edit and delete. Sign-in is SSO through a self-hosted OpenID Connect identity provider.

| App | Path | Stack |
|---|---|---|
| Web | [src/web](src/web) | Angular 22 · Angular Material · **AG Grid Community** (Infinite Row Model) · angular-oauth2-oidc |
| Events API | [src/api](src/api) | ASP.NET Core 10 Web API · EF Core 10 · SQL Server · FluentValidation |
| Identity Provider | [src/identity](src/identity) | ASP.NET Core 10 · ASP.NET Core Identity · **OpenIddict 7** (OIDC / OAuth 2.0) · Google & Microsoft sign-in |
| SSO Test Site | [src/sso-test-web](src/sso-test-web) | Angular 22: second OIDC client with public/private content to prove SSO (port 4300) |

## Quick start

```bash
dotnet dev-certs https --trust
cp .env.example .env && docker compose up -d          # SQL Server (set MSSQL_SA_PASSWORD first)
# set connection strings with dotnet user-secrets (see docs/LOCAL_DEVELOPMENT.md)
dotnet tool restore

dotnet run --project src/identity/EventManagement.Identity --launch-profile https   # https://localhost:5001
dotnet run --project src/api/EventManagement.Api --launch-profile https             # https://localhost:5101
cd src/web && npm ci && npm start                                                    # http://localhost:4200
```

Open http://localhost:4200, register, confirm via the on-screen link (Development), and sign in.
Full guide: **[docs/LOCAL_DEVELOPMENT.md](docs/LOCAL_DEVELOPMENT.md)**.

## Documentation

| Topic | Document |
|---|---|
| System & code architecture | [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) |
| SSO, tokens, roles, adding clients/APIs | [docs/AUTHENTICATION.md](docs/AUTHENTICATION.md) |
| **Security instructions (mandatory)** | [docs/SECURITY.md](docs/SECURITY.md) |
| Coding standards (general) | [docs/standards/CODING_STANDARDS.md](docs/standards/CODING_STANDARDS.md) |
| .NET / C# standards | [docs/standards/DOTNET.md](docs/standards/DOTNET.md) |
| Angular / TypeScript standards | [docs/standards/ANGULAR.md](docs/standards/ANGULAR.md) |
| **EF Core standards & migrations** | [docs/standards/EF_CORE_STANDARDS.md](docs/standards/EF_CORE_STANDARDS.md) |
| REST API guidelines & grid contract | [docs/standards/API_GUIDELINES.md](docs/standards/API_GUIDELINES.md) |
| AG Grid guidelines (adding a column) | [docs/standards/AG_GRID_GUIDELINES.md](docs/standards/AG_GRID_GUIDELINES.md) |
| Testing strategy | [docs/TESTING.md](docs/TESTING.md) |
| Deployment & go-live checklist | [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) |
| Architecture decisions | [docs/adr](docs/adr) |
| Contributing | [CONTRIBUTING.md](CONTRIBUTING.md) |

## Features (MVP)

- **Events list:** AG Grid Infinite Row Model with server-side paging (100-row blocks), multi-column sort,
  text/number/date column filters with floating filters, debounced quick search, column resize/reorder/pin,
  layout saved per browser, double-click to edit, and role-aware row actions.
- **Create / edit:** validated form (client + server), concurrency-safe updates (HTTP 409 + reload), and an unsaved-changes guard.
- **Delete:** confirmation dialog, then a soft delete with audit trail.
- **SSO:** register, confirm email, login, lockout, logout everywhere. Roles `Admin`/`EventManager` can write;
  everyone else signed in is read-only.

## Repository commands

```bash
dotnet build EventManagement.slnx        # warnings are errors
dotnet test  EventManagement.slnx        # + set EVENTMGMT_TEST_SQL to run the SQL Server integration tests
cd src/web && npm run lint && npm run test:ci && npm run build
node tests/e2e/sso-smoke.mjs             # against running services; see tests/e2e/README.md
```

In Development the API seeds 1,000 sample events so the grid has data immediately.
