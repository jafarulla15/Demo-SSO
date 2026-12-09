# SSO request flow, with real captured traffic

This is a recording of one real run against the four local apps, captured on **2026-12-03 at 13:38 UTC**.
Every request and response below happened. Nothing is invented. Only long values (cookies, JWTs) are
shortened with `…`.

You can produce your own recording at any time: see [Run it yourself](#run-it-yourself).

---

## The cast

| Who | URL | Role in OAuth/OIDC terms | `client_id` |
|---|---|---|---|
| **IdP** (`src/identity`) | `https://localhost:5001` | Authorization server / OpenID Provider. Owns users, passwords and the login page. Issues tokens. | n/a |
| **App A**: SSO Test Site (`src/sso-test-web`) | `http://localhost:4300` | Public client (browser SPA) | `sso-test-spa` |
| **App B**: Event Management (`src/web`) | `http://localhost:4200` | Public client (browser SPA) | `events-spa` |
| **API** (`src/api`) | `https://localhost:5101` | Resource server. Trusts tokens from the IdP. Never sees a password. | n/a, audience `events-api` |

Both apps are registered in [appsettings.Development.json](../../src/identity/EventManagement.Identity/appsettings.Development.json)
and synced into the database at start-up by [IdentitySeeder.cs](../../src/identity/EventManagement.Identity/Configuration/IdentitySeeder.cs).

## The test data used in this run

| Item | Value |
|---|---|
| Email | `student-20261203-25c3@example.test` |
| Password | `Learn-Sso-2026-demo` (rules: 12+ chars, upper, lower, digit) |
| User id (`sub`) assigned by the IdP | `dac16a55-76c9-4d1a-8d62-ca6eaad8ff1f` |
| Role given on registration | `EventManager` (Development default, `Idp:DefaultRoles`) |
| PKCE `code_verifier` (App A, secret, stays in the browser) | `X56OzTgZUrFK94LdcAGtGLw1LlzNXtGm7nE51DRexic` |
| PKCE `code_challenge` = base64url(SHA-256(verifier)) | `ZrGi1yT9CQA9H1SHk99Ss1xOO1GnJ1OVtM-BSFrZSyk` |
| `state` (App A) | `6ea3b338a7111a23` |
| `nonce` (App A) | `ff5bc6606a3c5510` |

These are throwaway values on a local development IdP. Never reuse a real password for testing.

---

## The whole picture

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser
    participant A as App A :4300
    participant I as IdP :5001
    participant P as API :5101
    participant C as App B :4200

    A->>I: GET /.well-known/openid-configuration + /jwks
    Note over B,I: Registration
    B->>I: GET + POST /Identity/Account/Register
    B->>I: GET /Identity/Account/ConfirmEmail?userId&code
    Note over B,I: Login (Authorization Code + PKCE)
    A->>B: redirect to /connect/authorize (code_challenge, state, nonce)
    B->>I: GET /connect/authorize  (no IdP cookie)
    I-->>B: 302 /Identity/Account/Login
    B->>I: POST /Identity/Account/Login (email, password)
    I-->>B: 302 /connect/authorize + Set-Cookie __Host-EventMgmt.Idp
    B->>I: GET /connect/authorize (with IdP cookie)
    I-->>B: 302 http://localhost:4300/auth/callback?code=…&state=…
    A->>I: POST /connect/token (code + code_verifier)
    I-->>A: access_token, id_token, refresh_token
    Note over A,P: Private resource
    A->>P: POST /api/v1/events/search  Authorization: Bearer <access_token>
    P-->>A: 200 rows
    Note over B,C: SSO
    C->>I: GET /connect/authorize (client_id=events-spa) — IdP cookie already there
    I-->>C: 302 :4200/auth/callback?code=…  (no login page!)
    C->>I: POST /connect/token
    Note over A,I: Refresh, then logout
    A->>I: POST /connect/token grant_type=refresh_token
    A->>I: GET /connect/logout  → cookie deleted
    C->>I: GET /connect/authorize prompt=none → error=login_required
```

Keep one idea in mind while reading: **there are two kinds of "logged in".**

1. **Logged in at the IdP**: the browser holds the cookie `__Host-EventMgmt.Idp` for `localhost:5001`.
   Only the IdP can read it. This is the *SSO session*.
2. **Logged in at an app**: the app holds its own tokens in `sessionStorage`. Each app has its own.

SSO is simply: app #2 sends the browser to the IdP, the IdP sees cookie #1 and hands out a code
without asking for a password.

---

## Step 0: the apps learn about the IdP (discovery)

When an app starts, `angular-oauth2-oidc` calls `loadDiscoveryDocumentAndTryLogin()`
([auth.service.ts](../../src/sso-test-web/src/app/core/auth.service.ts)). The API does the same on its first request.

```http
GET https://localhost:5001/.well-known/openid-configuration
```
```http
HTTP/1.1 200 OK
Content-Type: application/json;charset=UTF-8

{
  "issuer": "https://localhost:5001/",
  "authorization_endpoint": "https://localhost:5001/connect/authorize",
  "token_endpoint": "https://localhost:5001/connect/token",
  "end_session_endpoint": "https://localhost:5001/connect/logout",
  "userinfo_endpoint": "https://localhost:5001/connect/userinfo",
  "jwks_uri": "https://localhost:5001/.well-known/jwks",
  "grant_types_supported": ["authorization_code", "refresh_token"],
  "response_types_supported": ["code"],
  "scopes_supported": ["openid", "offline_access", "email", "profile", "roles", "events.api"],
  "id_token_signing_alg_values_supported": ["RS256"],
  "code_challenge_methods_supported": ["S256"],
  "prompt_values_supported": ["consent", "login", "none", "select_account"],
  "authorization_response_iss_parameter_supported": true,
  …
}
```

```http
GET https://localhost:5001/.well-known/jwks
```
```http
HTTP/1.1 200 OK

{ "keys": [ {
    "kid": "C691877303FDB1CE22DEE2C29E56353BF0A72264",
    "use": "sig", "kty": "RSA", "alg": "RS256", "e": "AQAB",
    "n": "rouggjgNBKpyA3-5EySm…",
    "x5t": "xpGHcwP9sc4i3uLCnlY1O_CnImQ"
} ] }
```

**What to notice**

- Only `authorization_code` and `refresh_token` grants exist. Implicit and password grants are off
  ([Program.cs](../../src/identity/EventManagement.Identity/Program.cs): `AllowAuthorizationCodeFlow().AllowRefreshTokenFlow()`).
- Only `S256` PKCE is allowed; `plain` was removed on purpose.
- The JWKS holds the IdP's **public** key. Anyone can check a token signature with it; only the IdP
  holds the private key that creates signatures. Remember `kid: C6918773…`; every token below carries it.

---

## Step 1: the private API refuses a caller without a token

```http
POST https://localhost:5101/api/v1/events/search
Origin: http://localhost:4300
Content-Type: application/json

{"startRow":0,"endRow":5}
```
```http
HTTP/1.1 401 Unauthorized
WWW-Authenticate: Bearer
Access-Control-Allow-Origin: http://localhost:4300
Content-Type: application/problem+json

{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.2","title":"Unauthorized","status":401}
```

The API has a *fallback policy* "authenticated user required" for every endpoint
([AuthenticationExtensions.cs](../../src/api/EventManagement.Api/Security/AuthenticationExtensions.cs)).
`WWW-Authenticate: Bearer` tells the caller what kind of credential is expected.

---

## Step 2: registration (happens on the IdP, not in the app)

The apps never see a password. The **Register** link on the IdP login page leads here.

### 2a. Load the form

```http
GET https://localhost:5001/Identity/Account/Register
```
```http
HTTP/1.1 200 OK
Content-Type: text/html; charset=utf-8
Set-Cookie: .AspNetCore.Antiforgery.lBYzXTEZd8Y=CfDJ8DSD_AYz0G5JlVGZtEk9…; path=/; samesite=strict; httponly
```

The HTML contains a hidden field `__RequestVerificationToken`. The cookie and the hidden field must
match on submit. This is **CSRF protection**: another website cannot read the hidden field, so it cannot
forge a valid POST.

### 2b. Submit

```http
POST https://localhost:5001/Identity/Account/Register
Cookie: .AspNetCore.Antiforgery.lBYzXTEZd8Y=CfDJ8DSD_AYz0G5J…
Content-Type: application/x-www-form-urlencoded

Input.Email=student-20261203-25c3@example.test
&Input.Password=Learn-Sso-2026-demo
&Input.ConfirmPassword=Learn-Sso-2026-demo
&__RequestVerificationToken=CfDJ8DSD_AYz0G5JlVGZ…
```
```http
HTTP/1.1 302 Found
Location: /Identity/Account/RegisterConfirmation?email=student-20261203-25c3@example.test&returnUrl=%2F
```

What happened in the IdP (315 ms):

1. ASP.NET Core Identity checked the password rules (`RequiredLength = 12`, digit, upper, lower).
2. It stored a row in `AspNetUsers` with a **hash** of the password (PBKDF2), never the password itself.
3. [ApplicationUserManager.CreateAsync](../../src/identity/EventManagement.Identity/Data/ApplicationUserManager.cs)
   added the role `EventManager` because `Idp:DefaultRoles = ["EventManager"]` in Development.
4. Notice: **no login cookie yet**. `RequireConfirmedAccount = true`, so the user must confirm the email first.

---

## Step 3: email confirmation

In Development no SMTP server is configured, so the confirmation link is printed on the
`RegisterConfirmation` page instead of being emailed (in Production the IdP refuses to start without SMTP).

```http
GET https://localhost:5001/Identity/Account/ConfirmEmail
    ?userId=dac16a55-76c9-4d1a-8d62-ca6eaad8ff1f
    &code=Q2ZESjhEU0QvQVl6MEc1SmxWR1p0RWs5bDdlOXl2TEt4NGtz…
    &returnUrl=%2F
```
```http
HTTP/1.1 200 OK
Content-Type: text/html; charset=utf-8

… Thank you for confirming your email. …
```

- `userId` is the new user's id. It will reappear as the `sub` claim in every token.
- `code` is a one-time token that only the IdP can create and check. Confirming sets
  `EmailConfirmed = 1` on the user row. Now the account can sign in.

---

## Step 4: App A starts the login (`/connect/authorize`)

The student opens `http://localhost:4300/private`. The route guard sees no token and calls
`oauth.initCodeFlow()`. Before redirecting, the library:

1. creates a random **`code_verifier`** and keeps it in `sessionStorage`;
2. computes **`code_challenge` = base64url(SHA-256(verifier))**;
3. creates a random **`state`** (anti-CSRF for the callback) and **`nonce`** (anti-replay for the ID token).

You can check the PKCE math yourself:

```powershell
node -e "console.log(require('crypto').createHash('sha256').update('X56OzTgZUrFK94LdcAGtGLw1LlzNXtGm7nE51DRexic').digest('base64url'))"
```

It prints `ZrGi1yT9CQA9H1SHk99Ss1xOO1GnJ1OVtM-BSFrZSyk`, the challenge below.

The browser is sent to the IdP (query string split over lines for reading; it is one URL):

```http
GET https://localhost:5001/connect/authorize
    ?client_id=sso-test-spa
    &redirect_uri=http://localhost:4300/auth/callback
    &response_type=code
    &scope=openid profile email roles offline_access events.api
    &state=6ea3b338a7111a23
    &nonce=ff5bc6606a3c5510
    &code_challenge=ZrGi1yT9CQA9H1SHk99Ss1xOO1GnJ1OVtM-BSFrZSyk
    &code_challenge_method=S256
```
```http
HTTP/1.1 302 Found
Location: https://localhost:5001/Identity/Account/Login?ReturnUrl=%2Fconnect%2Fauthorize%3Fclient_id%3Dsso-test-spa%26…%26prompt%3D
```

OpenIddict first validated the request: `client_id` exists, `redirect_uri` **exactly** matches a
registered URI, the scopes are allowed for this client, PKCE is present. Then
[AuthorizationController.Authorize](../../src/identity/EventManagement.Identity/Controllers/AuthorizationController.cs)
looked for the IdP cookie, found none, and issued a `Challenge`: "go log in, then come back to this exact URL".

| Scope | What it asks for |
|---|---|
| `openid` | "This is OIDC, give me an ID token." Puts `sub` in it. |
| `profile`, `email`, `roles` | Put `name`, `email`, `role` into the **ID token** too. |
| `offline_access` | Give me a **refresh token**. |
| `events.api` | Give me an **access token for the API** (audience `events-api`). |

---

## Step 5: login on the IdP

### 5a. Load the login page

```http
GET https://localhost:5001/Identity/Account/Login?ReturnUrl=%2Fconnect%2Fauthorize%3F…
```
```http
HTTP/1.1 200 OK
Cache-Control: no-cache,no-store
```

### 5b. Submit credentials

```http
POST https://localhost:5001/Identity/Account/Login?ReturnUrl=%2Fconnect%2Fauthorize%3F…
Cookie: .AspNetCore.Antiforgery.lBYzXTEZd8Y=CfDJ8DSD_AYz0G5J…; .AspNetCore.Mvc.CookieTempDataProvider=…
Content-Type: application/x-www-form-urlencoded

Input.Email=student-20261203-25c3@example.test
&Input.Password=Learn-Sso-2026-demo
&Input.RememberMe=false
&__RequestVerificationToken=CfDJ8DSD_AYz0G5JlVGZ…
```
```http
HTTP/1.1 302 Found
Location: /connect/authorize?client_id=sso-test-spa&redirect_uri=http%3A%2F%2Flocalhost%3A4300%2Fauth%2Fcallback&response_type=code&scope=openid%20profile%20email%20roles%20offline_access%20events.api&state=6ea3b338a7111a23&nonce=ff5bc6606a3c5510&code_challenge=ZrGi1yT9CQA9H1SHk99Ss1xOO1GnJ1OVtM-BSFrZSyk&code_challenge_method=S256&prompt=
Set-Cookie: __Host-EventMgmt.Idp=CfDJ8DSD_AYz0G5JlVGZtEk9…; path=/; secure; samesite=lax; httponly
```

**This `Set-Cookie` is the SSO session.** Its attributes matter:

| Attribute | Why |
|---|---|
| `__Host-` prefix | Browser only accepts it over HTTPS, for this exact host, path `/`. A subdomain cannot overwrite it. |
| `HttpOnly` | JavaScript (including any XSS) cannot read it. |
| `Secure` | Never sent over plain HTTP. |
| `SameSite=Lax` | Sent on top-level navigations from other sites (needed for the redirect dance), not on cross-site POSTs. |
| 8 h sliding lifetime | Set in [Program.cs](../../src/identity/EventManagement.Identity/Program.cs) `ConfigureApplicationCookie`. |

If the password had been wrong 5 times, the account would be locked for 15 minutes.

---

## Step 6: the IdP issues an authorization code

The browser follows the `Location` back to `/connect/authorize`, this time **with** the cookie:

```http
GET https://localhost:5001/connect/authorize?client_id=sso-test-spa&…&state=6ea3b338a7111a23&…
Cookie: __Host-EventMgmt.Idp=CfDJ8DSD_AYz0G5J…; …
```
```http
HTTP/1.1 302 Found
Cache-Control: no-store
Location: http://localhost:4300/auth/callback
          ?code=uzZgqkrNGysLn7MQZmCy3uWgBEQq0rsGY5VyaEIHzLI
          &state=6ea3b338a7111a23
          &iss=https%3A%2F%2Flocalhost%3A5001%2F
```

`AuthorizationController.Authorize` now:

1. reads the user from the cookie,
2. builds a `ClaimsIdentity` (`sub`, `email`, `name`, `role`…) in `CreateIdentityAsync`,
3. decides which claim goes to which token in `GetDestinations`,
4. stores a permanent *authorization* row (user + client) so tokens can be revoked later,
5. returns `SignIn(...)`. OpenIddict turns that into the redirect with a **code**.

**What App A checks on `/auth/callback`**

- `state` equals what it stored (`6ea3b338a7111a23`). If not, someone injected a code: reject.
- `iss` equals the expected issuer (mix-up attack protection).

The code is single-use and short-lived. On its own it is useless: whoever redeems it also needs the
verifier that never left App A.

---

## Step 7: code → tokens (`/connect/token`)

This is an XHR from App A's JavaScript, so it is a **cross-origin** request (4300 → 5001) allowed by
`Idp:CorsOrigins`.

```http
POST https://localhost:5001/connect/token
Origin: http://localhost:4300
Content-Type: application/x-www-form-urlencoded

grant_type=authorization_code
&client_id=sso-test-spa
&code=uzZgqkrNGysLn7MQZmCy3uWgBEQq0rsGY5VyaEIHzLI
&redirect_uri=http://localhost:4300/auth/callback
&code_verifier=X56OzTgZUrFK94LdcAGtGLw1LlzNXtGm7nE51DRexic
```
```http
HTTP/1.1 200 OK
Access-Control-Allow-Origin: http://localhost:4300
Cache-Control: no-store
Content-Type: application/json;charset=UTF-8

{
  "access_token": "eyJhbGciOiJSUzI1NiIsImtpZCI6IkM2OTE4Nzcz…",
  "token_type": "Bearer",
  "expires_in": 899,
  "scope": "openid profile email roles offline_access events.api",
  "id_token": "eyJhbGciOiJSUzI1NiIsImtpZCI6IkM2OTE4Nzcz…",
  "refresh_token": "eyJhbGciOiJSU0EtT0FFUCIsImVuYyI6IkEyNTZD…"
}
```

**Why no client secret?** A browser app cannot hide a secret: anyone can open DevTools. PKCE replaces it.
The IdP computes SHA-256 of the `code_verifier` it just received and compares it with the
`code_challenge` it saw in step 4. A thief who stole the code from the URL does not have the verifier.

### The three tokens, decoded

**Access token**: for the API. Header:

```json
{ "alg": "RS256", "kid": "C691877303FDB1CE22DEE2C29E56353BF0A72264", "typ": "at+jwt" }
```

Payload:

```json
{
  "iss": "https://localhost:5001/",
  "aud": "events-api",
  "sub": "dac16a55-76c9-4d1a-8d62-ca6eaad8ff1f",
  "client_id": "sso-test-spa",
  "scope": "openid profile email roles offline_access events.api",
  "email": "student-20261203-25c3@example.test",
  "name": "student-20261203-25c3@example.test",
  "preferred_username": "student-20261203-25c3@example.test",
  "role": "EventManager",
  "iat": 1796305125,
  "exp": 1796306025,
  "jti": "98238426-0c01-4e0b-9d63-c1485100ff8b",
  "oi_au_id": "353d93d1-cffc-4084-9e5a-bdb44e51fea1",
  "oi_tkn_id": "62502b47-23fe-4efd-81d9-1c60e99c2cc1"
}
```

`iat` = 13:38:45 UTC, `exp` = 13:53:45 UTC → **15 minutes**. `aud` = `events-api`: only the API should
accept it. `typ = at+jwt` marks it as an access token. The `oi_*` claims are OpenIddict bookkeeping
(authorization id and token id, used for revocation).

**ID token**: for App A itself ("who logged in?"). Header `typ` is plain `JWT`. Payload:

```json
{
  "iss": "https://localhost:5001/",
  "aud": "sso-test-spa",
  "azp": "sso-test-spa",
  "sub": "dac16a55-76c9-4d1a-8d62-ca6eaad8ff1f",
  "email": "student-20261203-25c3@example.test",
  "name": "student-20261203-25c3@example.test",
  "role": "EventManager",
  "nonce": "ff5bc6606a3c5510",
  "at_hash": "AKJQHGCrOoM-ASQLWK9MTg",
  "iat": 1796305125,
  "exp": 1796306325
}
```

App A verifies: signature (via JWKS), `iss`, `aud` = its own client id, `exp`, and that `nonce` is the
one it generated in step 4. `at_hash` binds this ID token to that exact access token.

**Refresh token**: header `alg: RSA-OAEP, enc: A256CBC-HS512, typ: oi_reft+jwt`. It is **encrypted**
(JWE, five dot-separated parts). The app cannot read it; it can only send it back to the IdP. Lifetime 8 h.

| | Access token | ID token | Refresh token |
|---|---|---|---|
| Audience | the API (`events-api`) | the app (`sso-test-spa`) | the IdP only |
| Purpose | authorize API calls | tell the app who the user is | get new access tokens silently |
| Readable by app | yes (signed, not encrypted) | yes | no (encrypted) |
| Lifetime here | 15 min | 20 min | 8 h |
| Send to the API? | **yes** | **never** | **never** |

App A stores them in `sessionStorage` (`oauth.setStorage(sessionStorage)`), so they vanish when the tab closes.

---

## Step 8: accessing the private resource

[auth.interceptor.ts](../../src/sso-test-web/src/app/core/auth.interceptor.ts) adds the header, but only
for URLs under `apiBaseUrl`, so the token never leaks to other sites.

### 8a. Read (policy `events.read`)

```http
POST https://localhost:5101/api/v1/events/search
Origin: http://localhost:4300
Authorization: Bearer eyJhbGciOiJSUzI1NiIsImtpZCI6IkM2OTE4NzczM…
Content-Type: application/json

{"startRow":0,"endRow":3,"sortModel":[{"colId":"startsAt","sort":"asc"}],"filterModel":{},"quickSearch":null}
```
```http
HTTP/1.1 200 OK
Access-Control-Allow-Origin: http://localhost:4300
Content-Type: application/json; charset=utf-8

{
  "rows": [
    { "id": "01a22d5e-a226-72f7-b47b-4fe952afd8ba", "title": "Testing Clinic #834", "category": "Conference",
      "venue": "Riverside Hotel Ballroom", "startsAt": "2026-06-03T09:00:00+00:00", "capacity": 320,
      "ticketPrice": 252, "status": "Completed" },
    { "id": "01a22d5e-a212-7286-9d43-9724c1bbaf39", "title": ".NET Forum #111", … },
    …
  ],
  "totalCount": 1001
}
```

**What the API did with the token, without calling the IdP** (JwtBearer middleware):

| Check | Value in the token | Expected (config) |
|---|---|---|
| Signature valid | signed with key `kid C6918773…` | key from the cached JWKS (step 0) |
| `iss` | `https://localhost:5001/` | `Auth:Authority` |
| `aud` | `events-api` | `Auth:Audience` |
| `exp` | 13:53:45 UTC | now + 30 s clock skew |
| header `typ` | `at+jwt` | `ValidTypes = ["at+jwt"]` |
| policy `events.read` | `scope` contains `events.api` | `RequiredScope` |

Then the controller runs, and `[Authorize(Policy = Policies.EventsRead)]` on
[EventsController](../../src/api/EventManagement.Api/Controllers/EventsController.cs) lets it through.

### 8b. Write (policy `events.write` = scope **and** role)

```http
POST https://localhost:5101/api/v1/events
Authorization: Bearer eyJhbGciOiJSUzI1NiIsImtpZCI6IkM2OTE4NzczM…
Content-Type: application/json

{"title":"SSO walkthrough demo event","category":"Workshop","venue":"Online",
 "startsAt":"2027-03-01T09:00:00Z","endsAt":"2027-03-01T12:00:00Z","capacity":40,"ticketPrice":15,"status":"Draft"}
```
```http
HTTP/1.1 201 Created
Location: https://localhost:5101/api/v1/events/01a23c21-02cb-7c14-8101-d85fb232de73

{ "id": "01a23c21-02cb-7c14-8101-d85fb232de73", "title": "SSO walkthrough demo event", …,
  "createdAt": "2026-12-03T13:38:46.2881895+00:00",
  "createdBy": "student-20261203-25c3@example.test", "rowVersion": "AAAAAAAAhNE=" }
```

`createdBy` came **from the token** (`email` claim, via [HttpCurrentUser](../../src/api/EventManagement.Api/Security/HttpCurrentUser.cs)), not from the request body. The
client cannot claim to be someone else. Allowed because `role = EventManager`. A user without that role
would get **403 Forbidden** (authenticated, but not allowed). The run then deleted the event:
`DELETE /api/v1/events/01a23c21-…` → `204 No Content`.

### 8c. Negative test: the ID token is not an API key

```http
POST https://localhost:5101/api/v1/events/search
Authorization: Bearer <the ID token from step 7>
```
```http
HTTP/1.1 401 Unauthorized
WWW-Authenticate: Bearer error="invalid_token", error_description="The audience '(null)' is invalid"
```

The ID token's audience is `sso-test-spa`, not `events-api`, so the API refuses it.

### 8d. Optional: `/connect/userinfo`

```http
GET https://localhost:5001/connect/userinfo
Authorization: Bearer eyJhbGciOiJSUzI1NiIsImtpZCI6IkM2OTE4NzczM…
```
```http
HTTP/1.1 200 OK

{ "sub": "dac16a55-76c9-4d1a-8d62-ca6eaad8ff1f", "email": "student-20261203-25c3@example.test",
  "email_verified": true, "name": "student-20261203-25c3@example.test",
  "preferred_username": "student-20261203-25c3@example.test", "role": ["EventManager"] }
```

---

## Step 9: SSO: App B signs in without a password

Same browser, now the student opens `http://localhost:4200` (Event Management). App B has **no
tokens** (different origin, different `sessionStorage`). It starts its own code flow with its own PKCE:

```http
GET https://localhost:5001/connect/authorize
    ?client_id=events-spa
    &redirect_uri=http://localhost:4200/auth/callback
    &response_type=code
    &scope=openid profile email roles offline_access events.api
    &state=appB-state
    &nonce=c139f2f80fbbb0a7
    &code_challenge=K4AKJXPHWgLiqFga4VtOPtcmK4KMDICF-HtJK_o3xLg
    &code_challenge_method=S256
Cookie: __Host-EventMgmt.Idp=CfDJ8DSD_AYz0G5J…        ← set in step 5, sent automatically
```
```http
HTTP/1.1 302 Found
Location: http://localhost:4200/auth/callback?code=tz45Stlnn1AAlgAb1r4gvyRUV5cTh_bVZoK4n5ksmNQ&state=appB-state&iss=https%3A%2F%2Flocalhost%3A5001%2F
```

**Compare with step 4**: same endpoint, but the answer is a code straight away instead of a redirect to
the login page. That is the entire trick of SSO. The user sees a quick flicker, no form.

```http
POST https://localhost:5001/connect/token
Origin: http://localhost:4200

grant_type=authorization_code&client_id=events-spa&code=tz45Stlnn1AAlgAb1r4gvyRUV5cTh_bVZoK4n5ksmNQ
&redirect_uri=http://localhost:4200/auth/callback&code_verifier=TTHJaw0b0Hs2NvQlBU7pM6_ofaWrTBlwZesGGsw7whY
```
→ `200 OK` with App B's own three tokens.

| Claim | App A's tokens | App B's tokens |
|---|---|---|
| `sub` | `dac16a55-76c9-4d1a-8d62-ca6eaad8ff1f` | `dac16a55-76c9-4d1a-8d62-ca6eaad8ff1f` (same person) |
| ID token `aud` | `sso-test-spa` | `events-spa` |
| access token `client_id` | `sso-test-spa` | `events-spa` |
| access token `aud` | `events-api` | `events-api` (same API) |
| `oi_au_id` (authorization) | `353d93d1-…` | `9ad8fe5b-…` (separate grant per app) |

Same user, separate tokens per app, one login.

---

## Step 10: refresh (no user, no redirect)

At 75 % of the access token's lifetime (`timeoutFactor: 0.75`, about 11 minutes) the library refreshes:

```http
POST https://localhost:5001/connect/token
Origin: http://localhost:4300
Content-Type: application/x-www-form-urlencoded

grant_type=refresh_token&client_id=sso-test-spa&refresh_token=eyJhbGciOiJSU0EtT0FFUCIsImVuYyI6IkEyNTZD…
```
```http
HTTP/1.1 200 OK

{ "access_token": "eyJ…(new, jti 7429f0f3-…)", "token_type": "Bearer", "expires_in": 900,
  "id_token": "eyJ…", "refresh_token": "eyJ…(rotated)" }
```

`AuthorizationController.Exchange` re-reads the user from the database on every refresh: a locked or
deleted user gets `invalid_grant`, and a role change shows up in the next access token. This is why a
short access-token lifetime plus refresh is safe.

---

## Step 11: global logout ends SSO for every app

```http
GET https://localhost:5001/connect/logout
    ?id_token_hint=eyJhbGciOiJSUzI1NiIsImtpZCI6IkM2OTE4NzczM…
    &post_logout_redirect_uri=http://localhost:4300/
Cookie: __Host-EventMgmt.Idp=CfDJ8DSD_AYz0G5J…
```
```http
HTTP/1.1 302 Found
Location: http://localhost:4300/
Set-Cookie: __Host-EventMgmt.Idp=; path=/; secure; samesite=lax; httponly      ← SSO cookie deleted
Set-Cookie: Identity.External=; …
Set-Cookie: Identity.TwoFactorUserId=; …
```

`post_logout_redirect_uri` must be registered for the client, or the IdP will not redirect there.

Proof that App B is affected too. It silently asks "is there still a session?" with `prompt=none`:

```http
GET https://localhost:5001/connect/authorize?client_id=events-spa&…&state=after-logout&prompt=none
```
```http
HTTP/1.1 302 Found
Location: http://localhost:4200/auth/callback?error=login_required&error_description=The%20user%20is%20not%20logged%20in.&state=after-logout&iss=…
```

Compare with step 9: same request, but now the answer is `error=login_required` instead of a code.

> One subtlety: an access token App B already received stays valid until its `exp` (at most 15 min),
> because the API checks tokens offline. Short lifetimes keep that window small. The next refresh fails.

---

## Cheat sheet: who holds what

| Thing | Lives in | Who can read it | Lifetime |
|---|---|---|---|
| Password hash | IdP database `AspNetUsers` | IdP only | until changed |
| `__Host-EventMgmt.Idp` (SSO session) | browser cookie jar, host `localhost:5001` | IdP only (HttpOnly) | 8 h sliding |
| `code_verifier` | App's `sessionStorage` | that app | one login |
| Authorization code | redirect URL | anyone who sees the URL, but useless without the verifier | single use, short |
| Access / ID / refresh tokens | App's `sessionStorage` | that app | 15 min / 20 min / 8 h |
| JWKS public key | IdP, cached by API and apps | everyone | until key rotation |

## Common errors you may hit while experimenting

| You see | Meaning |
|---|---|
| `invalid_request: The specified 'redirect_uri' is not valid for this client application` | `redirect_uri` does not exactly match `Idp:Clients[].RedirectUris` (port, path, trailing slash). |
| `invalid_grant` at `/connect/token` | code already used, expired, or `code_verifier` does not match the challenge. |
| API `401` + `invalid_token … audience` | you sent the ID token, or a token for another API. |
| API `401` + `… lifetime` / `expired` | access token past `exp`; refresh it. |
| API `403` | token is fine, but the user lacks the role for `events.write`. |
| `error=login_required` | `prompt=none` and no IdP session cookie. |
| CORS error in the browser console | the app origin is missing from `Idp:CorsOrigins` or the API's `Cors:AllowedOrigins`. |

---

## Run it yourself

With the IdP (5001), API (5101) running, the script [capture-flow.mjs](capture-flow.mjs) performs every
step above with a **new** test user and writes `flow.json` with all requests and responses.

```powershell
dotnet dev-certs https --export-path "$env:TEMP\devcert.pem" --format Pem --no-password
```
```powershell
$env:NODE_EXTRA_CA_CERTS = "$env:TEMP\devcert.pem"; node "docs/sso-walkthrough/capture-flow.mjs" "$env:TEMP\flow.json"
```

To watch the same thing in a real browser: open DevTools → **Network** → tick **Preserve log**, then go
to `http://localhost:4300/private`. Filter by `authorize`, `Login`, `callback`, `token` and `search`.
Under **Application → Cookies → https://localhost:5001** you will see `__Host-EventMgmt.Idp` appear after
login and disappear after logout. Under **Application → Session storage → http://localhost:4300** you will
see `access_token`, `id_token`, `refresh_token` and `PKCE_verifier`. Paste an access token into a
JWT decoder you run locally to see the claims from step 7.

Related: [AUTHENTICATION.md](../AUTHENTICATION.md) (design decisions) and the screenshot walkthrough in
[index.html](index.html).
