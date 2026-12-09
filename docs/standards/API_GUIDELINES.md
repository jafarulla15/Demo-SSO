# REST API Guidelines

## Conventions

- Base path: `/api/v{major}/<plural-resource>`, currently `v1`. Breaking changes go to `v2` and run side by side.
- JSON, camelCase, enums as strings, timestamps as ISO-8601 with offset (UTC from the server).
- IDs are GUIDs in the path: `/api/v1/events/{id:guid}`.

| Operation | Method & path | Success | Typical errors |
|---|---|---|---|
| Grid search | `POST /events/search` | 200 `{ rows, totalCount }` | 400 |
| Get one | `GET /events/{id}` | 200 `EventDto` | 404 |
| Create | `POST /events` | 201 + `Location` + `EventDto` | 400, 422 |
| Update (full) | `PUT /events/{id}` (body includes `rowVersion`) | 200 `EventDto` | 400, 404, 409, 422 |
| Delete (soft) | `DELETE /events/{id}` | 204 | 404 |

Search uses `POST` because the AG Grid filter model is a nested object that does not fit cleanly in a query
string. The operation is still safe and idempotent.

## Errors: RFC 9457 Problem Details

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "endsAt": ["End must be after start."] },
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"
}
```

| Status | Meaning | Source |
|---|---|---|
| 400 | Invalid input / unknown grid column or operator | `ValidationException`, `InvalidQueryException` |
| 401 | Missing/invalid/expired token | JwtBearer |
| 403 | Authenticated but not allowed | Authorization policy |
| 404 | Not found (or not visible to caller) | `NotFoundException` |
| 409 | Stale `rowVersion` | `ConcurrencyConflictException` |
| 422 | Business rule violated | `DomainException` |
| 429 | Rate limit exceeded | Rate limiter |
| 500 | Unexpected; details only in logs (by `traceId`) | anything else |

## Grid search contract

```jsonc
POST /api/v1/events/search
{
  "startRow": 0,           // ≥ 0
  "endRow": 100,           // > startRow, at most 500 rows per request
  "sortModel": [ { "colId": "startsAt", "sort": "desc" } ],   // ≤ 5
  "filterModel": {                                            // ≤ 20 columns, ≤ 5 conditions each
    "title":     { "filterType": "text",   "type": "contains", "filter": "summit" },
    "capacity":  { "filterType": "number", "type": "inRange",  "filter": 50, "filterTo": 500 },
    "startsAt":  { "filterType": "date",   "type": "greaterThan", "dateFrom": "2026-01-01 00:00:00" },
    "category":  { "filterType": "text", "operator": "OR", "conditions": [
                    { "filterType": "text", "type": "equals", "filter": "Workshop" },
                    { "filterType": "text", "type": "equals", "filter": "Meetup" } ] }
  },
  "quickSearch": "angular" // ≤ 200 chars; title/category/venue/description
}
```

Supported operators: text `contains notContains equals notEqual startsWith endsWith blank notBlank`;
number `equals notEqual lessThan lessThanOrEqual greaterThan greaterThanOrEqual inRange`;
date (whole UTC days) `equals notEqual lessThan lessThanOrEqual greaterThan greaterThanOrEqual inRange`.

Without a sort, rows are ordered by `startsAt desc`. `id` is always the final tie-breaker.

## Documentation

- OpenAPI document at `/openapi/v1.json` and Scalar UI at `/scalar` (**Development only**).
- Keep `[ProducesResponseType]` accurate. It is the contract.

## Evolving the API

- Additive changes (new optional fields, new endpoints) are non-breaking.
- Removing or renaming fields, changing types, or tightening validation is breaking and needs a new version.
- Mark deprecated endpoints in OpenAPI and announce them at least one release ahead.
