// Runs the real SSO flow against the local apps (Development only) and records every HTTP exchange as JSON.
// Usage and explanation: docs/sso-walkthrough/REQUEST_FLOW.md. Creates a new student-*@example.test user each run.
import crypto from 'node:crypto';
import fs from 'node:fs';

const IDP = process.env.IDP_URL ?? 'https://localhost:5001';
const API = process.env.API_URL ?? 'https://localhost:5101/api/v1';
const APP_A = 'http://localhost:4300'; // SSO Test Site  (client_id sso-test-spa)
const APP_B = 'http://localhost:4200'; // Event Management (client_id events-spa)
const stamp = new Date().toISOString().slice(0, 10).replaceAll('-', '');
const email = `student-${stamp}-${crypto.randomBytes(2).toString('hex')}@example.test`;
const password = 'Learn-Sso-2026-demo';
const SCOPE = 'openid profile email roles offline_access events.api';

const jar = new Map();
const log = [];
let current = null;
const step = (id, title) => { current = { id, title, exchanges: [] }; log.push(current); };

const short = (s, n = 60) => (s && s.length > n ? s.slice(0, n) + '…' : s);
const decode = (jwt) => JSON.parse(Buffer.from(jwt.split('.')[1], 'base64url').toString());
const header = (jwt) => JSON.parse(Buffer.from(jwt.split('.')[0], 'base64url').toString());
const abs = (loc) => new URL(loc, IDP).toString();
const csrf = (html) => html.match(/name="__RequestVerificationToken" type="hidden" value="([^"]+)"/)?.[1];

async function http(url, { method = 'GET', form, headers = {}, json, note, keepBody } = {}) {
  const cookieHeader = [...jar].map(([k, v]) => `${k}=${v}`).join('; ');
  const h = { ...headers };
  if (cookieHeader && url.startsWith(IDP)) h.cookie = cookieHeader;
  let body;
  if (form) { body = new URLSearchParams(form).toString(); h['content-type'] = 'application/x-www-form-urlencoded'; }
  if (json) { body = JSON.stringify(json); h['content-type'] = 'application/json'; }
  const t0 = Date.now();
  const res = await fetch(url, { method, headers: h, body, redirect: 'manual' });
  const ms = Date.now() - t0;
  const setCookies = [];
  for (const c of res.headers.getSetCookie()) {
    const [kv, ...attrs] = c.split(';');
    const i = kv.indexOf('=');
    const name = kv.slice(0, i), v = kv.slice(i + 1);
    setCookies.push({ name, value: short(v, 24), attrs: attrs.map((a) => a.trim()).filter((a) => !/^expires=/i.test(a)).join('; ') });
    if (v) jar.set(name, v); else jar.delete(name);
  }
  const ct = res.headers.get('content-type') ?? '';
  const text = await res.text();
  let resBody = null;
  if (ct.includes('json')) resBody = JSON.parse(text || 'null');
  else if (keepBody) resBody = text;
  const reqHeaders = {};
  for (const [k, v] of Object.entries(h)) {
    if (k === 'cookie') reqHeaders.Cookie = v.split('; ').map((p) => { const [n, ...r] = p.split('='); return `${n}=${short(r.join('='), 16)}`; }).join('; ');
    else if (k === 'authorization') reqHeaders.Authorization = short(v, 48);
    else reqHeaders[k.replace(/(^|-)\w/g, (m) => m.toUpperCase())] = v;
  }
  const resHeaders = {};
  for (const k of ['location', 'content-type', 'access-control-allow-origin', 'www-authenticate', 'cache-control']) {
    if (res.headers.get(k)) resHeaders[k.replace(/(^|-)\w/g, (m) => m.toUpperCase())] = res.headers.get(k);
  }
  current.exchanges.push({
    note, method, url,
    request: { headers: reqHeaders, form: form ? Object.fromEntries(Object.entries(form).map(([k, v]) => [k, k === '__RequestVerificationToken' ? short(v, 20) : v])) : undefined, json },
    response: { status: res.status, ms, headers: resHeaders, setCookies, body: resBody && typeof resBody === 'object' ? resBody : undefined },
  });
  return { res, text, json: resBody, location: res.headers.get('location') };
}

const pkce = () => {
  const verifier = crypto.randomBytes(32).toString('base64url');
  return { verifier, challenge: crypto.createHash('sha256').update(verifier).digest('base64url') };
};
const authorizeUrl = (clientId, origin, p, state, extra = {}) => `${IDP}/connect/authorize?` + new URLSearchParams({
  client_id: clientId, redirect_uri: `${origin}/auth/callback`, response_type: 'code', scope: SCOPE,
  state, nonce: crypto.randomBytes(8).toString('hex'), code_challenge: p.challenge, code_challenge_method: 'S256', ...extra,
});

// ---------------------------------------------------------------------------------------------
step('discovery', 'Both apps read the IdP discovery document and signing keys');
const disc = await http(`${IDP}/.well-known/openid-configuration`, { note: 'angular-oauth2-oidc: loadDiscoveryDocument()' });
await http(disc.json.jwks_uri, { note: 'Public keys used to check token signatures (the API fetches this too)' });

step('anon-api', 'Calling the private API with no token');
await http(`${API}/events/search`, { method: 'POST', headers: { origin: APP_A }, json: { startRow: 0, endRow: 5 }, note: 'No Authorization header' });

// ---------------------------------------------------------------------------------------------
step('register', 'Registration on the IdP (ASP.NET Core Identity)');
let r = await http(`${IDP}/Identity/Account/Register`, { note: 'Load the form (gets anti-forgery cookie + hidden token)', keepBody: true });
r = await http(`${IDP}/Identity/Account/Register`, { method: 'POST', note: 'Submit the form', form: {
  'Input.Email': email, 'Input.Password': password, 'Input.ConfirmPassword': password, __RequestVerificationToken: csrf(r.text) } });

step('confirm', 'Email confirmation');
r = await http(abs(r.location), { note: 'Development: no SMTP, so the confirmation link is shown on this page', keepBody: true });
const confirmHref = r.text.match(/id="confirm-link" href="([^"]+)"/)?.[1]?.replaceAll('&amp;', '&');
r = await http(abs(confirmHref), { note: 'Click the link: userId + one-time code', keepBody: true });
const confirmed = r.text.includes('Thank you for confirming');

// ---------------------------------------------------------------------------------------------
step('authorize', 'App A (localhost:4300) sends the browser to /connect/authorize');
const pA = pkce();
const stateA = crypto.randomBytes(8).toString('hex');
r = await http(authorizeUrl('sso-test-spa', APP_A, pA, stateA), { note: 'User clicked "Private content"; authGuard → initCodeFlow()' });

step('login', 'Login on the IdP');
const loginUrl = abs(r.location);
r = await http(loginUrl, { note: 'Follow the redirect to the login page', keepBody: true });
r = await http(loginUrl, { method: 'POST', note: 'Submit email + password', form: {
  'Input.Email': email, 'Input.Password': password, 'Input.RememberMe': 'false', __RequestVerificationToken: csrf(r.text) } });
const idpCookieSet = current.exchanges.at(-1).response.setCookies.find((c) => c.name.includes('EventMgmt.Idp'));

step('code', 'Back at /connect/authorize, now with the IdP session cookie');
r = await http(abs(r.location), { note: 'Same authorize URL, replayed after login' });
const cbA = new URL(r.location);

step('token', 'App A exchanges the code for tokens');
r = await http(`${IDP}/connect/token`, { method: 'POST', headers: { origin: APP_A }, note: 'From JavaScript (CORS) — no client secret, the PKCE verifier proves it is the same app', form: {
  grant_type: 'authorization_code', client_id: 'sso-test-spa', code: cbA.searchParams.get('code'),
  redirect_uri: `${APP_A}/auth/callback`, code_verifier: pA.verifier } });
const tokA = r.json;

// ---------------------------------------------------------------------------------------------
step('api', 'App A calls the private API with the access token');
await http(`${API}/events/search`, { method: 'POST', headers: { origin: APP_A, authorization: `Bearer ${tokA.access_token}` },
  json: { startRow: 0, endRow: 3, sortModel: [{ colId: 'startsAt', sort: 'asc' }], filterModel: {}, quickSearch: null }, note: 'authInterceptor adds the Bearer header' });
await http(`${API}/events/search`, { method: 'POST', headers: { origin: APP_A, authorization: `Bearer ${tokA.id_token}` },
  json: { startRow: 0, endRow: 3 }, note: 'Negative test: sending the ID token instead of the access token' });
const created = await http(`${API}/events`, { method: 'POST', headers: { origin: APP_A, authorization: `Bearer ${tokA.access_token}` },
  json: { title: 'SSO walkthrough demo event', category: 'Workshop', venue: 'Online', startsAt: '2027-03-01T09:00:00Z', endsAt: '2027-03-01T12:00:00Z', capacity: 40, ticketPrice: 15, status: 'Draft' },
  note: 'Write call: needs role Admin or EventManager (policy events.write)' });
if (created.json?.id) await http(`${API}/events/${created.json.id}`, { method: 'DELETE', headers: { origin: APP_A, authorization: `Bearer ${tokA.access_token}` }, note: 'Clean up the demo event (soft delete)' });

step('userinfo', 'Optional: ask the IdP who the token belongs to');
await http(`${IDP}/connect/userinfo`, { headers: { authorization: `Bearer ${tokA.access_token}` }, note: '/connect/userinfo' });

// ---------------------------------------------------------------------------------------------
step('sso', 'App B (localhost:4200) signs in with NO password: this is SSO');
const pB = pkce();
r = await http(authorizeUrl('events-spa', APP_B, pB, 'appB-state'), { note: 'Different client_id, different redirect_uri, same browser cookie' });
const cbB = new URL(r.location);
r = await http(`${IDP}/connect/token`, { method: 'POST', headers: { origin: APP_B }, note: 'App B exchanges its own code', form: {
  grant_type: 'authorization_code', client_id: 'events-spa', code: cbB.searchParams.get('code'),
  redirect_uri: `${APP_B}/auth/callback`, code_verifier: pB.verifier } });
const tokB = r.json;

step('refresh', 'Access token expires after 15 min: refresh without the user');
r = await http(`${IDP}/connect/token`, { method: 'POST', headers: { origin: APP_A }, note: 'setupAutomaticSilentRefresh() at 75% of lifetime', form: {
  grant_type: 'refresh_token', client_id: 'sso-test-spa', refresh_token: tokA.refresh_token } });
const tokA2 = r.json;

step('logout', 'Global sign-out ends the SSO session for every app');
await http(`${IDP}/connect/logout?` + new URLSearchParams({ id_token_hint: tokA.id_token, post_logout_redirect_uri: `${APP_A}/` }), { note: 'AuthService.logout()' });
const pC = pkce();
await http(authorizeUrl('events-spa', APP_B, pC, 'after-logout', { prompt: 'none' }), { note: 'App B silently checks for a session (prompt=none)' });

// ---------------------------------------------------------------------------------------------
const out = {
  capturedAt: new Date().toISOString(),
  testUser: { email, password, confirmed },
  pkceA: { ...pA, method: 'S256', state: stateA },
  idpCookie: idpCookieSet,
  tokensA: {
    raw: { access_token: tokA.access_token, id_token: tokA.id_token, refresh_token: short(tokA.refresh_token, 40) },
    accessHeader: header(tokA.access_token), access: decode(tokA.access_token),
    idHeader: header(tokA.id_token), id: decode(tokA.id_token),
    refreshFormat: tokA.refresh_token.split('.').length === 5 ? 'JWE (encrypted, opaque to the app)' : 'opaque',
  },
  tokensB: { access: decode(tokB.access_token), id: decode(tokB.id_token) },
  refreshedAccess: tokA2.access_token ? decode(tokA2.access_token) : null,
  steps: log,
};
const outFile = process.argv[2] ?? 'flow.json';
fs.writeFileSync(outFile, JSON.stringify(out, null, 2));
console.log('wrote', outFile);
console.log('user', email, 'confirmed', confirmed, 'steps', log.length);
for (const s of log) for (const e of s.exchanges) console.log(s.id.padEnd(10), e.method.padEnd(6), String(e.response.status).padEnd(4), short(e.url.replace(/\?.*/, ''), 70), e.response.headers.Location ? '→ ' + short(e.response.headers.Location, 70) : '');
