# End-to-end SSO smoke test

`sso-smoke.mjs` drives the real protocol flow the browser performs, against running services:

register → confirm email → `/connect/authorize` (PKCE S256) → login → code exchange → token contents →
API grid search/filters → create/delete → 401 cases → refresh → code-replay revocation → SSO reuse →
userinfo → logout.

It needs no dependencies, only Node 24 (built-in `fetch`).

```bash
# with the IdP (:5001) and API (:5101) running in Development:
dotnet dev-certs https --export-path devcert.pem --format Pem --no-password   # Node does not read the Windows store
NODE_EXTRA_CA_CERTS=devcert.pem node tests/e2e/sso-smoke.mjs
```

Override the targets with `IDP_URL`, `API_URL` (including `/api/v1`), and `SPA_URL` (must match a registered redirect origin).

**Development only.** It relies on the on-screen confirmation link (no SMTP configured) and on the
`EventManager` default role. Each run creates a new `e2e-<timestamp>@example.test` user.
Delete the generated `devcert.pem`/`devcert.key` afterwards; they are git-ignored.

UI-level browser tests (Playwright) are the next step; see [docs/TESTING.md](../../docs/TESTING.md).
