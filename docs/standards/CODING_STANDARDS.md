# Coding Standards

Rules for this repository. **Tooling enforces most of them**: `.editorconfig` plus .NET analyzers with
`TreatWarningsAsErrors` on the backend, and ESLint with `strict` TypeScript on the frontend. If the build passes,
formatting and most style rules are already satisfied. This document covers what tools cannot check.

Language-specific details:
- [DOTNET.md](DOTNET.md): C# / ASP.NET Core
- [ANGULAR.md](ANGULAR.md): Angular / TypeScript
- [EF_CORE_STANDARDS.md](EF_CORE_STANDARDS.md): data access & migrations
- [API_GUIDELINES.md](API_GUIDELINES.md): REST contract
- [AG_GRID_GUIDELINES.md](AG_GRID_GUIDELINES.md): grids end to end
- [../SECURITY.md](../SECURITY.md): mandatory security rules

## General principles

1. **Readable over clever.** Code is read far more often than it is written.
2. **Small, focused units.** Methods ≤ ~30 lines and classes ≤ ~300 lines as a guideline; split when a name needs "And".
3. **One source of truth.** Limits (e.g. `Event.TitleMaxLength`) are defined once and referenced by
   validators, EF configuration and (mirrored) the Angular form.
4. **Fail fast and loudly at boundaries.** Validate input at the edge, validate configuration at startup
   (`ValidateOnStart`), and throw on impossible states. Never swallow exceptions silently.
5. **No speculative generality.** Build for the current requirement. Abstractions are extracted at the
   second real use, not the first.
6. **Comments explain *why*, not *what*.** If code needs a *what* comment, rename things instead.
7. **No dead code, no commented-out code, no TODO without a ticket id** (`// TODO(EVT-123): ...`).

## Naming

| Thing | Convention | Example |
|---|---|---|
| C# types, methods, properties | PascalCase | `EventService.SearchAsync` |
| C# private fields | `_camelCase` | `_columns` |
| C# async methods | `…Async` suffix | `GetAsync` |
| Interfaces | `I` prefix | `IEventService` |
| TS classes/types/interfaces | PascalCase, **no** `I` prefix | `EventListItem` |
| TS variables/functions | camelCase | `loadLayout()` |
| TS constants (module-level) | UPPER_SNAKE | `LAYOUT_STORAGE_KEY` |
| Angular files | kebab-case + type suffix | `event-list.component.ts`, `events-api.service.ts` |
| JSON over the wire | camelCase | `startsAt`, `rowVersion` |
| DB tables | plural PascalCase | `Events` |
| URLs | lowercase, plural nouns, kebab-case | `/api/v1/events/{id}` |

Use domain language consistently: *Event*, *Venue*, *Capacity*, *Status*. Do not mix synonyms such as *Session* or *Place*.

## Git workflow

- Branch from `main`: `feature/EVT-123-short-name`, `fix/EVT-456-...`, `chore/...`.
- Commit messages follow [Conventional Commits](https://www.conventionalcommits.org): `feat(events): add capacity filter`.
- One logical change per PR, ideally < 400 changed lines (excluding generated migrations and lockfiles).
- PRs need one approval and green CI. Squash-merge.

## Definition of done

- [ ] Builds with zero warnings; lint passes
- [ ] Unit tests for new logic; existing tests green
- [ ] Security checklist in the PR template ticked
- [ ] Migrations reviewed (if any)
- [ ] Docs/ADR updated when behaviour, configuration or architecture changed
- [ ] Manually verified in the running app
