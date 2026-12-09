# ADR-0003: AG Grid Community Infinite Row Model with a whitelisted server-side query engine

- **Status:** Accepted
- **Date:** 2026-11-30

## Context

The list must scale beyond what fits in the browser while supporting sort, column filters and
search, using **AG Grid Community** only. The Server-Side Row Model is Enterprise.

## Decision

- Use the **Infinite Row Model**: the grid requests blocks (`startRow`/`endRow`) with its `sortModel`/`filterModel`.
- The API accepts AG Grid's models **as-is** (`POST /search`) and translates them with `GridColumnMap<T>`:
  a per-entity whitelist that maps column ids to compile-time expressions, with typed handlers for text, number, date and enum,
  and closure-captured values so EF Core parameterises them.
- Return `totalCount` per block so the grid knows the last row.

Rejected: Dynamic LINQ / string-built SQL (injection risk and runtime errors), and OData (heavier, a different
filter grammar from the grid, and more surface area).

## Consequences

- Adding a filterable column means one line in the map plus a test ([AG_GRID_GUIDELINES.md](../standards/AG_GRID_GUIDELINES.md)).
- `COUNT(*)` runs per block. This is fine up to ~10⁶ rows with indexes. Beyond that, cache counts or return
  `lastRow = -1` until the end is reached.
- The engine is generic, so other entities reuse it unchanged.
