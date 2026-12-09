# CLAUDE.md: guidance for AI coding assistants

Event Management MVP: Angular SPA (`src/web`), ASP.NET Core API (`src/api`), OpenIddict identity
provider (`src/identity`), SQL Server. Read [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) first.

## Non-negotiables

- Follow [docs/SECURITY.md](docs/SECURITY.md). Never add secrets to files, never weaken token validation,
  never add `[AllowAnonymous]` or `innerHTML`/HTML cell renderers, never build SQL or LINQ from strings.
- Respect the layer rule: Domain ← Application ← Infrastructure ← Api. Domain has no dependencies.
- NuGet versions go only in `Directory.Packages.props`. The build treats warnings as errors.
- EF model change ⇒ add a migration with the commands in
  [docs/standards/EF_CORE_STANDARDS.md](docs/standards/EF_CORE_STANDARDS.md#migrations) and review it.
- New grid column ⇒ follow [docs/standards/AG_GRID_GUIDELINES.md](docs/standards/AG_GRID_GUIDELINES.md)
  (whitelist in `EventService.Columns`, keys equal Angular `field`).
- Angular: standalone + OnPush + signals + `@if/@for`, HTTP only in `features/*/data/*-api.service.ts`.

## Verify before claiming done

```bash
dotnet build EventManagement.slnx && dotnet test EventManagement.slnx
cd src/web && npm run lint && npm run test:ci && npm run build
```

## Where things are

| Need | File |
|---|---|
| Grid filter/sort engine | `src/api/EventManagement.Application/Common/Grid/GridColumnMap.cs` |
| Event use cases | `src/api/EventManagement.Application/Events/EventService.cs` |
| Error → HTTP mapping | `src/api/EventManagement.Api/Infrastructure/GlobalExceptionHandler.cs` |
| API auth policies | `src/api/EventManagement.Api/Security/` |
| OIDC endpoints / token claims | `src/identity/EventManagement.Identity/Controllers/AuthorizationController.cs` |
| Clients/scopes/roles seeding | `src/identity/EventManagement.Identity/Configuration/IdentitySeeder.cs` |
| SPA auth | `src/web/src/app/core/auth/` |
| Grid page | `src/web/src/app/features/events/event-list/` |
