# Event Management – Web (Angular)

Angular 22 SPA: AG Grid Community 36 (Infinite Row Model), Angular Material 22, angular-oauth2-oidc (Code + PKCE).

Node is pinned with Volta (`"volta"` in `package.json`, Node 24 LTS).

```bash
npm ci
npm start          # http://localhost:4200 (needs the IdP on :5001 and the API on :5101)
npm run lint
npm run test:ci    # headless Chrome
npm run build      # dist/event-management-web
```

Runtime settings are in `public/config.json` (API URL, OIDC issuer, client id). Replace this file per environment;
there is no rebuild. It is public, so it must never contain secrets.

Standards: [../../docs/standards/ANGULAR.md](../../docs/standards/ANGULAR.md) ·
Grid: [../../docs/standards/AG_GRID_GUIDELINES.md](../../docs/standards/AG_GRID_GUIDELINES.md) ·
Security: [../../docs/SECURITY.md](../../docs/SECURITY.md)
