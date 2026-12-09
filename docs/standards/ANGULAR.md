# Angular / TypeScript Standards

Target: **Angular 22**, standalone components, signals, strict TypeScript + strict templates.
Enforced by `tsconfig.json` (`strict`, `noUnused*`, `strictTemplates`, extended diagnostics as errors)
and `eslint.config.js` (`npm run lint`).

## Structure

```
src/app/
  core/        app-wide singletons, imported by app.config/routes only
               auth/ config/ http/ layout/ notifications/
  shared/      reusable, stateless UI building blocks (no feature knowledge)
  features/
    <feature>/
      data/            <feature>.models.ts, <feature>-api.service.ts  (only place with URLs)
      <page>/          component .ts/.html/.scss (+ .spec.ts)
      <feature>.routes.ts   lazy-loaded from app.routes.ts
```

- Features never import from other features. Shared code moves to `shared/` or `core/`.
- Import across folders with path aliases: `@core/…`, `@shared/…`, `@features/…`. Use relative imports only within a feature.
- Lazy-load every feature (`loadChildren`). Heavy libraries (AG Grid) must only be imported inside lazy features.

## Components

- Standalone, `ChangeDetectionStrategy.OnPush` (lint error otherwise), selector prefix `app-`.
- `inject()` instead of constructor parameters. Use `input()`/`output()` signal APIs and `signal`/`computed` for state.
- Use the built-in control flow (`@if`, `@for` with `track`, `@switch`). `*ngIf`/`*ngFor` are lint errors.
- Templates over ~40 lines go in a `.html` file. Keep styles component-scoped, and limit global styles to theme tokens and AG Grid cell classes.
- Smart (route) components orchestrate. Presentational pieces receive inputs and emit outputs.
- No logic in templates beyond simple expressions. Move it into `computed()`.

## RxJS

- Every subscription in a component ends with `takeUntilDestroyed(...)`, or use `toSignal`.
- Prefer `switchMap` for "latest wins" (search), and `exhaustMap`/disabled buttons for submit.
- Do not nest `subscribe` calls. Compose with operators.

## Forms

- Use typed reactive forms (`FormGroup<{…}>`, `nonNullable: true`).
- Client validators mirror server limits (see `EVENT_LIMITS`). **The server stays authoritative**, so always map
  `400` ProblemDetails `errors` back onto controls (see `EventFormComponent.handleSaveError`).
- Guard dirty forms with a `canDeactivate` guard.
- Send dates to the API as ISO-8601 UTC (`toISOString()`) and display them in the user's locale.

## HTTP

- Only `data/*-api.service.ts` uses `HttpClient`. Components never build URLs.
- `apiBaseUrl` comes from runtime `config.json` (`APP_CONFIG`), never hard-coded.
- The global `errorInterceptor` handles 0/401/403/429/5xx. Features handle 400/404/409/422 in context.

## Security

See [../SECURITY.md](../SECURITY.md) §2 and §5: no `innerHTML`, no `bypassSecurityTrust*`, no HTML-string
cell renderers, tokens stay in `sessionStorage`, and no secrets in `config.json`.

## Accessibility

- The `templateAccessibility` ESLint rules are on. Icon-only buttons need `aria-label`.
- Every form control has a `<mat-label>`. Errors use `<mat-error>`.
- Use `aria-live="polite"` for counts and status that change asynchronously.

## Testing

- `npm run test:ci` runs specs headless. Test services with `HttpTestingController`, guards and interceptors
  directly, and components with `TestBed` plus harnesses when behaviour matters.
- Name spec files `<file>.spec.ts` next to the file they test.
