# Testing Strategy

| Layer | What | Tooling | Location | Status |
|---|---|---|---|---|
| Unit (.NET) | Domain invariants, validators, grid filter/sort translation | xUnit | `tests/EventManagement.Application.Tests` | ✅ in place |
| Unit (Angular) | API client, interceptors, guards, form logic | Jasmine + Karma (headless) | `src/web/src/**/*.spec.ts` | ✅ in place (starter set) |
| Integration + API (.NET) | Full HTTP pipeline on **real SQL Server**: 401/403 policies, CRUD, rowversion 409, soft delete + audit, validation ProblemDetails, grid filters/sort/paging/collation | xUnit + `WebApplicationFactory` + test JWT key | `tests/EventManagement.Api.IntegrationTests` | ✅ in place (skipped when `EVENTMGMT_TEST_SQL` is unset) |
| SSO smoke (protocol E2E) | register → confirm → authorize (PKCE) → login → token → API → refresh → code-replay revocation → SSO reuse → logout | Node 24 script, no deps | `tests/e2e/sso-smoke.mjs` | ✅ in place (27 checks) |
| UI end-to-end | Browser: sign-in → grid scroll/filter → create/edit/delete | Playwright | `tests/e2e` | ⏭ before go-live |

## Why no EF InMemory / SQLite

The grid relies on SQL Server behaviour: case-insensitive collation for `LIKE`, `DateTimeOffset`
ordering, `rowversion` concurrency, filtered indexes and check constraints. InMemory and SQLite behave
differently or cannot translate these, so they would produce false confidence. Pure logic is unit-tested
with LINQ-to-Objects (`GridColumnMapTests`). Anything database-dependent belongs in integration tests on SQL Server.

## Conventions

- .NET test names: `Method_State_ExpectedResult`. Angular: `describe('Unit') / it('does x when y')`.
- One behaviour per test, Arrange/Act/Assert.
- Test data is synthetic. **No production data or real PII** in tests or fixtures.
- Integration tests create a uniquely named database per run (`EventMgmt_IntegrationTests_<guid>`), apply the real
  migrations (not `EnsureCreated`), and drop it afterwards. Tests in the shared host use unique data, never fixed IDs.
- Integration tests authenticate with JWTs signed by a per-run test key that replaces the IdP's JWKS. Every other part of the pipeline
  (policies, validation, EF, SQL) is production code.

## Running

```bash
dotnet test EventManagement.slnx                     # unit tests; integration tests report "Skipped"

# integration tests against any SQL Server (no Database= part; the tests create/drop their own):
EVENTMGMT_TEST_SQL="Server=.\SQLEXPRESS;Integrated Security=True;TrustServerCertificate=True;Encrypt=True" \
  dotnet test tests/EventManagement.Api.IntegrationTests

cd src/web && npm run test:ci                        # Angular (headless Chrome)
```

CI runs the integration tests against a SQL Server service container (see `.github/workflows/ci.yml`).
The SSO smoke test runs against live services; see [tests/e2e/README.md](../tests/e2e/README.md).

Coverage: `dotnet test --collect:"XPlat Code Coverage"`. Target ≥ 80 % lines on `Domain` and `Application`.
UI coverage is not gated.
