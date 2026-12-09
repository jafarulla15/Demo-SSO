# ADR-0004: Layered API without a repository layer over EF Core

- **Status:** Accepted
- **Date:** 2026-11-30

## Decision

Four projects (Domain → Application → Infrastructure → Api). The Application layer depends on
`IApplicationDbContext` (exposing `DbSet<T>`), not on generic repositories. No MediatR in the MVP.

## Rationale

`DbContext` already is a unit of work and `DbSet` a repository. Wrapping them hides `IQueryable`
composition (projection, paging, the grid engine) and adds code without adding testability, because
data-access tests need a real database anyway ([TESTING.md](../TESTING.md)).

## Consequences

- The Application layer references `Microsoft.EntityFrameworkCore` (a pragmatic leak, accepted).
- Revisit if a second persistence technology appears, or if services grow large enough to warrant CQRS handlers.
