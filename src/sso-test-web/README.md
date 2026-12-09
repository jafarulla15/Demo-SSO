# SSO Test Site (Angular 22)

A second, independent OIDC client (`sso-test-spa`) of the Event Management Identity Provider, used to
**prove single sign-on works**. It runs at http://localhost:4300.

| Page | Access | Shows |
|---|---|---|
| Home `/` | public | SSO status, step-by-step test guide, `prompt=none` / `prompt=login` buttons |
| Public content `/public` | anyone | static content; no token, no IdP call |
| Private content `/private` | signed in (route guard) | profile, roles, ID/access token claims, **Call Events API**, refresh token |

Header buttons: **Sign in**, **Sign out (this app)** (forget local tokens; the IdP session stays, so the next sign-in
needs no password), and **Sign out everywhere** (ends the IdP session for every app).

```bash
npm ci
npm start          # http://localhost:4300 (IdP :5001 and API :5101 must be running)
npm run lint
npm run test:ci    # Vitest
npm run build
```

The client is registered in the IdP's `appsettings.Development.json` (`Idp:Clients` → `sso-test-spa`).
Runtime settings: `public/config.json`. More: [docs/AUTHENTICATION.md](../../docs/AUTHENTICATION.md#sso-test-site).
