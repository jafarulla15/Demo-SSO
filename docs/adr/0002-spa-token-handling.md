# ADR-0002: SPA as a public OIDC client with tokens in sessionStorage

- **Status:** Accepted for MVP; revisit before handling sensitive data
- **Date:** 2026-11-30

## Context

Current guidance (OAuth 2.0 for Browser-Based Apps, IETF draft) ranks patterns from most to least
secure: **BFF** (tokens never reach the browser) → token-mediating backend → browser-only public client
with PKCE.

## Decision

For the MVP the Angular app is a **public client** (Authorization Code + PKCE via `angular-oauth2-oidc`):
- tokens in `sessionStorage` (per tab, gone on close; not `localStorage`)
- access tokens 15 min; refresh tokens rolling, 8 h max, revoked when the authorization is revoked or the user is locked
- bearer token only sent to `apiBaseUrl`
- strict CSP on the SPA host to reduce XSS likelihood

## Consequences

- An XSS in the SPA could read tokens for the life of the tab. Mitigations: Angular auto-escaping, a lint ban on
  `innerHTML`/HTML renderers, CSP, and short token lifetimes.
- **Hardening path:** add a BFF (ASP.NET Core host for the SPA, cookie session, YARP proxy to the API).
  The API and IdP need no changes; the SPA drops `angular-oauth2-oidc` and uses same-origin cookies.
