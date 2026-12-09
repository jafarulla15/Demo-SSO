# ADR-0001: OpenIddict + ASP.NET Core Identity as the Identity Provider

- **Status:** Accepted
- **Date:** 2026-11-30

## Context

We need SSO across current and future apps with OpenID Connect / OAuth 2.0, self-hosted on .NET and backed by
SQL Server, with user registration and login owned by us.

## Options

| Option | Pros | Cons |
|---|---|---|
| **OpenIddict 7 + ASP.NET Core Identity** | Apache-2.0, no licence cost; certified-grade protocol implementation; full control of login UX; EF Core stores | We write the authorize/token controller (~250 lines); fewer turnkey admin screens |
| Duende IdentityServer | Mature, rich features, admin UI ecosystem | Commercial licence required above the community threshold |
| Keycloak | Feature-complete, admin console | Java stack and a separate operational skill set; customising login UX is harder |
| Entra ID / Auth0 / Cognito (SaaS) | No ops, MFA and social login included | Per-user cost, vendor lock-in; "own Identity" requirement not met |

## Decision

OpenIddict in **passthrough mode** on top of ASP.NET Core Identity, in its own service and database.
Authorization Code + PKCE and refresh tokens only. Signed (not encrypted) JWT access tokens so APIs
validate with stock `JwtBearer`.

## Consequences

- Clients, scopes and roles are configuration-driven (`IdentitySeeder`).
- We own account-security features (email sender, 2FA enforcement, admin screens) as product work.
- Moving to a SaaS IdP later only changes `Authority` in APIs and the issuer in clients, because the protocol is standard.
