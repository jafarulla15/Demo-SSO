// End-to-end smoke test of the real SSO flow, as a browser would perform it:
// register → confirm email → /connect/authorize → login → code + PKCE → token → API → refresh → logout.
// Usage: see tests/e2e/README.md. Development only: relies on the on-screen email confirmation link and the EventManager default role.
import crypto from 'node:crypto';

const IDP = process.env.IDP_URL ?? 'https://localhost:5001';
const API = process.env.API_URL ?? 'https://localhost:5101/api/v1';
const SPA = process.env.SPA_URL ?? 'http://localhost:4200';
const CLIENT_ID = 'events-spa';
const REDIRECT = `${SPA}/auth/callback`;
const email = `e2e-${Date.now()}@example.test`;
const password = 'Correct-Horse-42-battery';

const jar = new Map();
const results = [];
const check = (name, ok, detail = '') => { results.push({ name, ok, detail }); console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${detail ? '  — ' + detail : ''}`); if (!ok) process.exitCode = 1; };

async function http(url, { method = 'GET', form, headers = {}, json } = {}) {
  const h = { ...headers, cookie: [...jar].map(([k, v]) => `${k}=${v}`).join('; ') };
  let body;
  if (form) { body = new URLSearchParams(form).toString(); h['content-type'] = 'application/x-www-form-urlencoded'; }
  if (json) { body = JSON.stringify(json); h['content-type'] = 'application/json'; }
  const res = await fetch(url, { method, headers: h, body, redirect: 'manual' });
  for (const c of res.headers.getSetCookie()) { const [kv] = c.split(';'); const i = kv.indexOf('='); const v = kv.slice(i + 1); if (v) jar.set(kv.slice(0, i), v); else jar.delete(kv.slice(0, i)); }
  return res;
}
const abs = (loc) => new URL(loc, IDP).toString();
const token = (html) => html.match(/name="__RequestVerificationToken" type="hidden" value="([^"]+)"/)?.[1];
const decode = (jwt) => JSON.parse(Buffer.from(jwt.split('.')[1], 'base64url').toString());

// 1. Register
let res = await http(`${IDP}/Identity/Account/Register`);
let html = await res.text();
res = await http(`${IDP}/Identity/Account/Register`, { method: 'POST', form: { 'Input.Email': email, 'Input.Password': password, 'Input.ConfirmPassword': password, __RequestVerificationToken: token(html) } });
check('register redirects to confirmation page', res.status === 302, `status ${res.status}`);

// 2. Confirm email (Development: link shown on screen because no SMTP is configured)
html = await (await http(abs(res.headers.get('location')))).text();
const confirmHref = html.match(/id="confirm-link" href="([^"]+)"/)?.[1]?.replaceAll('&amp;', '&');
check('dev confirmation link displayed', !!confirmHref);
res = await http(abs(confirmHref));
check('email confirmed', res.status === 200 && (await res.text()).includes('Thank you for confirming'));

// 3. Authorize with PKCE (S256) → must redirect to login
const verifier = crypto.randomBytes(32).toString('base64url');
const challenge = crypto.createHash('sha256').update(verifier).digest('base64url');
const state = crypto.randomBytes(8).toString('hex');
const authorizeUrl = `${IDP}/connect/authorize?` + new URLSearchParams({
  client_id: CLIENT_ID, response_type: 'code', redirect_uri: REDIRECT,
  scope: 'openid profile email roles offline_access events.api',
  code_challenge: challenge, code_challenge_method: 'S256', state, nonce: 'n-' + state,
});
res = await http(authorizeUrl);
const loginUrl = res.headers.get('location') ?? '';
check('authorize without session → login page', res.status === 302 && loginUrl.includes('/Identity/Account/Login'));

// 4. Login
html = await (await http(abs(loginUrl))).text();
res = await http(abs(loginUrl), { method: 'POST', form: { 'Input.Email': email, 'Input.Password': password, 'Input.RememberMe': 'false', __RequestVerificationToken: token(html) } });
check('login succeeds', res.status === 302, `→ ${res.headers.get('location')?.slice(0, 40)}`);

// 5. Back to authorize → code to the SPA redirect URI
res = await http(abs(res.headers.get('location')));
const callback = new URL(res.headers.get('location') ?? 'http://invalid/');
check('authorize issues code to SPA callback', callback.origin + callback.pathname === REDIRECT && !!callback.searchParams.get('code'));
check('state round-trips', callback.searchParams.get('state') === state);

// 6. Token exchange (with SPA Origin → CORS must allow it)
const tokenRes = await http(`${IDP}/connect/token`, { method: 'POST', headers: { origin: SPA }, form: {
  grant_type: 'authorization_code', client_id: CLIENT_ID, code: callback.searchParams.get('code'), redirect_uri: REDIRECT, code_verifier: verifier } });
const tokens = await tokenRes.json();
check('token endpoint returns access/id/refresh tokens', tokenRes.ok && tokens.access_token && tokens.id_token && tokens.refresh_token, tokens.error ?? '');
check('token endpoint CORS allows SPA origin', tokenRes.headers.get('access-control-allow-origin') === SPA);

const at = decode(tokens.access_token);
const atHeader = JSON.parse(Buffer.from(tokens.access_token.split('.')[0], 'base64url').toString());
check('access token: typ at+jwt, aud events-api, scope events.api', atHeader.typ === 'at+jwt' && [].concat(at.aud).includes('events-api') && String(at.scope).includes('events.api'), `typ=${atHeader.typ} aud=${at.aud}`);
check('access token carries EventManager role (Development default)', [].concat(at.role ?? []).includes('EventManager'));
const idt = decode(tokens.id_token);
check('id token has email + name', idt.email === email && !!idt.name);

// 6b. CROSS-APP SSO: a second client app (SSO Test Site) gets a code WITHOUT a login prompt,
//     because the IdP session cookie from the first sign-in is reused.
const SSO2 = process.env.SSO_TEST_URL ?? 'http://localhost:4300';
const v2a = crypto.randomBytes(32).toString('base64url');
res = await http(`${IDP}/connect/authorize?` + new URLSearchParams({
  client_id: 'sso-test-spa', response_type: 'code', redirect_uri: `${SSO2}/auth/callback`,
  scope: 'openid profile email roles offline_access events.api',
  code_challenge: crypto.createHash('sha256').update(v2a).digest('base64url'), code_challenge_method: 'S256',
  state: 'sso2', nonce: 'sso2', prompt: 'none',
}));
const sso2Callback = new URL(res.headers.get('location') ?? 'http://invalid/');
check('SSO: second app gets a code silently (prompt=none, no login page)', sso2Callback.origin === SSO2 && !!sso2Callback.searchParams.get('code'),
  sso2Callback.searchParams.get('error') ?? '');
const sso2Tokens = await (await http(`${IDP}/connect/token`, { method: 'POST', headers: { origin: SSO2 }, form: {
  grant_type: 'authorization_code', client_id: 'sso-test-spa', code: sso2Callback.searchParams.get('code'),
  redirect_uri: `${SSO2}/auth/callback`, code_verifier: v2a } })).json();
const sso2Id = decode(sso2Tokens.id_token ?? 'x.e30.x');
check('SSO: second app sees the SAME user (sub) with its own audience', sso2Id.sub === idt.sub && [].concat(sso2Id.aud).includes('sso-test-spa'));
res = await http(`${API}/events/search`, { method: 'POST', headers: { authorization: `Bearer ${sso2Tokens.access_token}`, origin: SSO2 }, json: { startRow: 0, endRow: 1 } });
check('SSO: API accepts the second app\'s token (CORS ok)', res.ok && res.headers.get('access-control-allow-origin') === SSO2);

// 8. Call the API
const auth = { authorization: `Bearer ${tokens.access_token}`, origin: SPA };
res = await http(`${API}/events/search`, { method: 'POST', headers: auth, json: { startRow: 0, endRow: 100, sortModel: [{ colId: 'startsAt', sort: 'desc' }], filterModel: {}, quickSearch: null } });
const page = await res.json();
check('API search returns first block + total', res.ok && page.rows.length === 100 && page.totalCount >= 1000, `total=${page.totalCount}`);
check('API CORS allows SPA origin', res.headers.get('access-control-allow-origin') === SPA);

res = await http(`${API}/events/search`, { method: 'POST', headers: auth, json: { startRow: 0, endRow: 50, sortModel: [], quickSearch: 'angular',
  filterModel: { status: { filterType: 'text', type: 'equals', filter: 'Published' }, ticketPrice: { filterType: 'number', type: 'lessThan', filter: 100 } } } });
const filtered = await res.json();
check('API filters + quick search', res.ok && filtered.rows.every((r) => r.status === 'Published' && r.ticketPrice < 100 && /angular/i.test(r.title)), `matched=${filtered.totalCount}`);

res = await http(`${API}/events`, { method: 'POST', headers: auth, json: { title: 'E2E created event', category: 'Workshop', venue: 'Online', startsAt: '2027-03-01T09:00:00Z', endsAt: '2027-03-01T12:00:00Z', capacity: 40, ticketPrice: 15, status: 'Published' } });
const created = await res.json();
check('API create (EventManager)', res.status === 201 && created.createdBy === email);
res = await http(`${API}/events/${created.id}`, { method: 'DELETE', headers: auth });
check('API delete', res.status === 204);

res = await http(`${API}/events/search`, { method: 'POST', json: { startRow: 0, endRow: 10 } });
check('API without token → 401', res.status === 401);
res = await http(`${API}/events/search`, { method: 'POST', headers: { authorization: `Bearer ${tokens.id_token}` }, json: { startRow: 0, endRow: 10 } });
check('API rejects ID token used as bearer', res.status === 401);

// 9. Refresh
res = await http(`${IDP}/connect/token`, { method: 'POST', form: { grant_type: 'refresh_token', client_id: CLIENT_ID, refresh_token: tokens.refresh_token } });
const refreshed = await res.json();
check('refresh token grant issues new access token', res.ok && refreshed.access_token && refreshed.access_token !== tokens.access_token);

// 9b. Authorization-code replay is rejected AND revokes tokens already issued from that code (RFC 6749 §4.1.2)
res = await http(`${IDP}/connect/token`, { method: 'POST', form: { grant_type: 'authorization_code', client_id: CLIENT_ID, code: callback.searchParams.get('code'), redirect_uri: REDIRECT, code_verifier: verifier } });
check('authorization code replay rejected', res.status === 400);
res = await http(`${IDP}/connect/token`, { method: 'POST', form: { grant_type: 'refresh_token', client_id: CLIENT_ID, refresh_token: refreshed.refresh_token } });
check('code replay revoked the issued refresh token', res.status === 400);

// 10. Userinfo + logout
// Userinfo needs a fresh sign-in: the replay above revoked the earlier tokens. The IdP session cookie
// still exists, so this authorize completes silently (that is the SSO).
const v2 = crypto.randomBytes(32).toString('base64url');
res = await http(authorizeUrl.replace(challenge, crypto.createHash('sha256').update(v2).digest('base64url')));
const code2 = new URL(res.headers.get('location') ?? 'http://invalid/').searchParams.get('code');
check('SSO: second authorize completes without a login prompt', !!code2);
const t2 = await (await http(`${IDP}/connect/token`, { method: 'POST', form: { grant_type: 'authorization_code', client_id: CLIENT_ID, code: code2, redirect_uri: REDIRECT, code_verifier: v2 } })).json();
res = await http(`${IDP}/connect/userinfo`, { headers: { authorization: `Bearer ${t2.access_token}` } });
const ui = await res.json();
check('userinfo returns profile', res.ok && ui.email === email);
res = await http(`${IDP}/connect/token`, { method: 'POST', form: { grant_type: 'authorization_code', client_id: CLIENT_ID, code: 'bogus', redirect_uri: REDIRECT, code_verifier: v2 } });
check('invalid code rejected', res.status === 400);
res = await http(`${IDP}/connect/logout?` + new URLSearchParams({ id_token_hint: tokens.id_token, post_logout_redirect_uri: `${SPA}/` }));
check('logout redirects to SPA', res.status === 302 && res.headers.get('location')?.startsWith(SPA));
res = await http(authorizeUrl.replace(state, state + 'x'));
check('after logout, authorize requires login again', (res.headers.get('location') ?? '').includes('/Identity/Account/Login'));
res = await http(`${IDP}/connect/authorize?` + new URLSearchParams({
  client_id: 'sso-test-spa', response_type: 'code', redirect_uri: `${SSO2}/auth/callback`, scope: 'openid',
  code_challenge: challenge, code_challenge_method: 'S256', state: 'after-logout', prompt: 'none',
}));
check('single logout: second app now gets login_required', new URL(res.headers.get('location') ?? 'http://invalid/').searchParams.get('error') === 'login_required');

// 11. External providers: when configured, the login page offers them and the challenge targets the provider.
html = await (await http(`${IDP}/Identity/Account/Login`)).text();
for (const [name, host] of [['Google', 'accounts.google.com'], ['Microsoft', 'login.microsoftonline.com']]) {
  if (!html.includes(`value="${name}"`)) { console.log(`SKIP  ${name} sign-in (not configured)`); continue; }
  res = await http(`${IDP}/Identity/Account/ExternalLogin?returnUrl=%2F`, { method: 'POST', form: { provider: name, __RequestVerificationToken: token(html) } });
  const target = new URL(res.headers.get('location') ?? 'http://invalid/');
  check(`${name}: login button redirects to ${host} with our callback`, target.host === host
    && (target.searchParams.get('redirect_uri') ?? '').startsWith(`${IDP}/signin-${name === 'Google' ? 'google' : 'microsoft'}`));
}

const failed = results.filter((r) => !r.ok).length;
console.log(`\n${results.length - failed}/${results.length} checks passed`);
