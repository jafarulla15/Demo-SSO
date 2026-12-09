# Architecture

## System context

```
 ┌──────────────────────┐   1. redirect (code + PKCE)   ┌───────────────────────────────┐
 │  Angular SPA         │ ────────────────────────────▶ │  Identity Provider (IdP)      │
 │  src/web             │ ◀──────────────────────────── │  src/identity                 │
 │  http://localhost:4200│   2. code → tokens (XHR)     │  ASP.NET Core Identity        │
 └─────────┬────────────┘                               │  + OpenIddict (OIDC/OAuth 2.0)│
           │ 3. Bearer access token (JWT, aud=events-api)│  https://localhost:5001       │
           ▼                                            └──────────────┬────────────────┘
 ┌──────────────────────┐   4. JWKS / discovery (cached)               │
 │  Events REST API     │ ─────────────────────────────────────────────┘
 │  src/api             │
 │  https://localhost:5101                       ┌───────────────────────────────┐
 └─────────┬────────────┘                        │ SQL Server                    │
           └──────── EF Core ──────────────────▶ │  EventManagement        (API) │
                                                 │  EventManagementIdentity(IdP) │
                     IdP ── EF Core ───────────▶ └───────────────────────────────┘
```

| Component | Tech | Responsibility |
|---|---|---|
| **Web** (`src/web`) | Angular 22, Angular Material, AG Grid Community 36 (Infinite Row Model), angular-oauth2-oidc | UI. Holds no business rules beyond input UX. |
| **Identity** (`src/identity`) | ASP.NET Core 10, ASP.NET Core Identity (default UI), OpenIddict 7 | Registration, login, lockout, SSO session, token issuance. The single source of truth for *who* a user is and their roles. |
| **API** (`src/api`) | ASP.NET Core 10 Web API, EF Core 10, FluentValidation | Event CRUD + grid search. Validates JWTs, enforces authorization, owns the event data. |
| **SQL Server** | 2019+ / Azure SQL | Two databases, one per service. Services never read each other's database. |

Any future app (admin portal, mobile app, another API) joins SSO by being registered as a client
in the IdP. See [AUTHENTICATION.md](AUTHENTICATION.md#adding-a-new-client-application).

## API internal structure (Clean Architecture, pragmatic)

```
EventManagement.Api            → HTTP only: controllers, authN/Z, ProblemDetails, middleware, Program.cs
   │ references
   ▼
EventManagement.Infrastructure → EF Core DbContext, entity configurations, migrations, interceptors
   │ references
   ▼
EventManagement.Application    → use cases (services), DTOs, validators, grid query engine, abstractions
   │ references
   ▼
EventManagement.Domain         → entities, invariants, enums. ZERO dependencies.
```

Dependency rule: arrows point inward only. `Domain` must not reference anything;
`Application` must not reference `Infrastructure` or ASP.NET Core.

Deliberate simplifications (see [ADR-0004](adr/0004-no-repository-over-ef-core.md)):
- **No generic repository / unit of work** on top of EF Core. `IApplicationDbContext` exposes `DbSet<T>`.
- **No MediatR/CQRS.** One service per aggregate (`IEventService`). Introduce handlers only when a service grows past ~300 lines or cross-cutting pipeline behaviour is needed.
- **Exceptions for expected failures** (`NotFoundException`, `ConcurrencyConflictException`, `DomainException`, `ValidationException`) mapped centrally to ProblemDetails by `GlobalExceptionHandler`.

## Request flow: grid block load

1. AG Grid needs rows 100–199 → `IDatasource.getRows` → `POST /api/v1/events/search`
   with `{ startRow, endRow, sortModel, filterModel, quickSearch }`.
2. `EventsController.Search` → `EventService.SearchAsync`.
3. `GridRequestValidator` bounds the request (≤500 rows, ≤5 sorts, ≤20 filters).
4. Quick search → `LIKE` on title/category/venue/description.
5. `GridColumnMap<Event>` translates each column filter into a **typed, parameterised** expression.
   Unknown columns/operators → `400`. See [ADR-0003](adr/0003-server-side-grid-with-infinite-row-model.md).
6. `COUNT(*)` for the total, then `ORDER BY … , Id OFFSET … FETCH …` projected straight into `EventListItemDto`.
7. Response `{ rows, totalCount }` → `successCallback(rows, totalCount)`.

## Cross-cutting concerns

| Concern | Where |
|---|---|
| Audit (`CreatedAt/By`, `UpdatedAt/By`) | `AuditingInterceptor` (only place they are written) |
| Soft delete | `AuditingInterceptor` turns `Remove()` into `IsDeleted=1`; global query filter hides them |
| Optimistic concurrency | SQL `rowversion` → `RowVersion` on DTO → sent back on PUT → `409` on mismatch |
| Errors | RFC 9457 ProblemDetails + `traceId`; no internals leaked |
| Logging | Serilog, structured, request logging; no PII/secrets ([SECURITY.md](SECURITY.md#logging)) |
| Health | `/health/live` (process), `/health/ready` (DB) on both services |
| Rate limiting | Per user (`sub`) or IP, fixed window, `RateLimiting:PermitLimitPerMinute` |
| Config | `appsettings.json` (safe defaults) → `appsettings.{Env}.json` → user-secrets / env vars / vault |

## Repository layout

```
.
├── src/
│   ├── identity/EventManagement.Identity/     IdP (Identity + OpenIddict)
│   │   ├── Configuration/                     IdpOptions, IdentitySeeder (clients/scopes/roles from config)
│   │   ├── Controllers/AuthorizationController.cs   /connect/authorize|token|userinfo|logout
│   │   ├── Data/                              DbContext, ApplicationUser(Manager), Roles, Migrations/
│   │   └── Pages/                             landing + error page (Identity UI is the RCL default)
│   ├── api/
│   │   ├── EventManagement.Domain/            Event aggregate, AuditableEntity
│   │   ├── EventManagement.Application/       EventService, DTOs, validators, Common/Grid engine
│   │   ├── EventManagement.Infrastructure/    AppDbContext, Configurations/, Interceptors/, Migrations/
│   │   └── EventManagement.Api/               Controllers/, Security/, Infrastructure/, Program.cs
│   └── web/                                   Angular app
│       └── src/app/
│           ├── core/        singletons: auth, config, http interceptors, layout, notifications
│           ├── shared/      reusable presentational pieces (confirm dialog)
│           └── features/
│               └── events/  data/ (models, API client), event-list/ (AG Grid), event-form/
├── tests/
│   ├── EventManagement.Application.Tests/     xUnit unit tests (domain, validators, grid engine)
│   ├── EventManagement.Api.IntegrationTests/  WebApplicationFactory + real SQL Server
│   └── e2e/sso-smoke.mjs                      protocol-level SSO + API smoke test
├── docs/                                      ← you are here
├── deploy/web/nginx.conf                      reference SPA hosting config (used by src/web/Dockerfile)
├── */Dockerfile                               one per app (IdP, API, web); build from repo root
├── docker-compose.yml                         local SQL Server
├── Directory.Build.props / Directory.Packages.props   shared build settings / central NuGet versions
└── EventManagement.slnx
```
