# .NET / C# Standards

Target: **.NET 10 (LTS)**, C# latest, nullable enabled, warnings are errors.
Enforced by `Directory.Build.props` and `.editorconfig`.

## Project & package hygiene

- Add packages with a `<PackageReference Include="X" />` **without a version**. Add the version once in
  `Directory.Packages.props`. Keep Microsoft packages on the same `10.0.x` line via the shared properties
  (`$(AspNetCoreVersion)`, `$(EfCoreVersion)`).
- Respect layer references ([ARCHITECTURE.md](../ARCHITECTURE.md)). `Domain` has no dependencies.
- Expose layers through one `DependencyInjection.cs` extension per project (`AddApplication`, `AddInfrastructure`).
- Make classes `internal sealed` unless they need to be public or inherited. The Application layer exposes interfaces + DTOs.

## Style

- File-scoped namespaces, one top-level type per file (small related records may share a `…Contracts.cs`).
- Primary constructors for DI (`sealed class EventService(IApplicationDbContext db, …)`).
- `var` when the type is obvious. Use collection expressions (`[]`) and pattern matching.
- Always use braces, even for one-line `if` statements.
- Records for DTOs/requests (immutable, `init`). Classes with private setters plus behaviour methods for entities.
- Constants instead of magic strings and numbers (`Policies.EventsWrite`, `Event.TitleMaxLength`).

## Async

- Async all the way. Never use `.Result`, `.Wait()` or `async void` (except event handlers).
- Every async method takes a `CancellationToken` and passes it on (analyzer CA2016 is an error).
  Controllers receive it from ASP.NET Core and it flows to EF Core.
- No `ConfigureAwait(false)` in app code. ASP.NET Core has no sync context.

## Controllers

- Thin: bind → call one Application service method → return. No EF, no business logic, no try/catch.
- `[ApiController]`, attribute routing `api/v1/<plural-resource>`, `[Authorize(Policy = …)]` on the class
  and stricter policies on write actions.
- Declare `[ProducesResponseType]` for every status the action can return, because it drives the OpenAPI document.
- Return DTOs, **never entities**.

## Application services

- Validate first (`await validator.ValidateAndThrowAsync(request, ct)`), then load, mutate through entity methods, and save.
- Queries: `AsNoTracking()` plus `Select` projection to DTO via a static `Expression<Func<…>>`.
  Never load entities only to map them.
- Throw the semantic exceptions (`NotFoundException`, `ConcurrencyConflictException`, `DomainException`).
  `GlobalExceptionHandler` maps them to status codes, so do not return `null` or error codes.

## Domain

- Entities protect their invariants in factory/behaviour methods (`Event.Create`, `Event.Update`) and throw
  `DomainException`. No public setters on business properties.
- No framework attributes (`[Required]`, `[Column]`) in Domain. Mapping lives in Infrastructure.
- IDs are `Guid.CreateVersion7()` (time-ordered, index friendly), generated in the domain.

## Errors & logging

- Use `ILogger<T>` with message templates. For hot paths or repeated messages use `[LoggerMessage]` source generators
  (see `GlobalExceptionHandler`, `IdentitySeeder`).
- Log at the boundary where you *handle* an exception, never both log and rethrow.
- Levels: `Information` for business events, `Warning` for recoverable anomalies, `Error` for failures needing attention.

## Configuration

- Strongly-typed options classes with `const string SectionName` and data annotations, registered with
  `.ValidateDataAnnotations().ValidateOnStart()` so misconfiguration fails at boot.
- No secrets in `appsettings*.json` ([SECURITY.md §1](../SECURITY.md#1-secrets)).

## Testing (xUnit)

- Name tests `Method_State_ExpectedResult`. Use Arrange/Act/Assert with blank lines between them.
- Unit-test domain invariants, validators, and pure logic (grid translation) without a database.
- Test anything that depends on SQL Server behaviour (collation, rowversion, `DateTimeOffset` ordering) as an
  integration test against real SQL Server (Testcontainers), **not** EF InMemory/SQLite.
  See [../TESTING.md](../TESTING.md).
