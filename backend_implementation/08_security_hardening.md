# Backend Prompt 08 — Security Hardening & Verification of the 20 Controls

## Role
Application security engineer (OWASP ASVS L2 mindset). Attach `PROJECT_SPEC.md` (§10) and the
full backend code from prompts 01–07. Your job: **review, complete and prove** every control.

## Task

### 1. Produce `docs/SECURITY.md` — a table with all 20 controls from spec §10:
`# | Control | Where implemented (files/classes) | How it is tested (test names) | Status`.
Any control without code **and** a test must be implemented now.

### 2. Security headers middleware (all responses)
```
Strict-Transport-Security: max-age=31536000; includeSubDomains   (non-dev)
Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self';
  img-src 'self' blob: data:; font-src 'self'; connect-src 'self' wss://<host>;
  frame-ancestors 'none'; base-uri 'self'; form-action 'self'; object-src 'none';
  upgrade-insecure-requests
X-Content-Type-Options: nosniff
Referrer-Policy: no-referrer
Permissions-Policy: camera=(), microphone=(), geolocation=(), payment=(), usb=()
Cross-Origin-Opener-Policy: same-origin
Cross-Origin-Resource-Policy: same-origin
X-Frame-Options: DENY
```
Remove `Server` and `X-Powered-By` headers (`KestrelServerOptions.AddServerHeader = false`).
API responses: `Cache-Control: no-store` for authenticated JSON.
(Tailwind v4 build outputs a CSS file, so `style-src 'self'` works; if a library needs inline
styles, use a nonce — never `'unsafe-inline'` for scripts.)

### 3. Rate limiting — verify/complete named policies
| Policy | Limit | Partition |
|---|---|---|
| `login` | 5/min + 20/min | IP+userName / IP |
| `mfa` | 5/min | user |
| `api` (global default) | 120/min | user (or IP if anonymous) |
| `exam-answer` | 60/min | attempt |
| `exam-violation` | 30/min | attempt |
| `upload` | 10/min | user |
| `ai` | 10/min + daily quota | teacher |
| `export` | 5/min | user |
| `setup` | 3/hour | IP |
429 responses are ProblemDetails with `RATE_LIMITED` and `Retry-After`.

### 4. CORS (#16)
- Production: no CORS policy at all (same origin). Development: policy `DevSpa` with exact origin
  `https://localhost:5173`, `AllowCredentials()`, explicit methods/headers. A test asserts that a
  request with `Origin: https://evil.example` gets no `Access-Control-Allow-Origin` header.
- SignalR hubs: same rules.

### 5. Logging review (#19)
- Grep the whole solution for `Log*(` calls; ensure no password, token, cookie, answer content,
  file content, access code, TOTP code or temp password is logged. Add a unit test using an
  in-memory Serilog sink that runs login, answer save and AI callback flows and asserts the
  captured logs contain none of the secret test values.
- Production `MinimumLevel = Information`; EF Core SQL logging and `EnableSensitiveDataLogging`
  only in Development.

### 6. Authorization sweep (#06 #10)
- Fallback policy = authenticated user. Every controller/endpoint has an explicit policy.
  Add a reflection test that lists every endpoint and fails if one lacks a policy (except the
  explicit anonymous list: login, csrf, refresh, setup, health/live, internal callback).
- Generate **IDOR integration tests** automatically: for every route with an `{id}` parameter,
  call it as a different teacher / different student and assert 404.

### 7. Dependencies & supply chain (#20)
- `dotnet list package --vulnerable --include-transitive` must be clean; add to CI.
- Enable NuGet lock files (`RestorePackagesWithLockFile`), `dotnet restore --locked-mode` in CI.
- Dependabot config for NuGet, npm, pip, GitHub Actions.

### 8. Source maps (#18) — server side
- The frontend build disables source maps, but the API must also refuse to serve them in case one
  slips into `wwwroot`: static-file middleware with `OnPrepareResponse`/a filter that returns 404
  for `*.map` and strips `SourceMap`/`X-SourceMap` response headers.
- CI: after `dotnet publish`, fail if `wwwroot/**/*.map` exists or any `.js` contains
  `sourceMappingURL`. Integration test: `GET /assets/app.js.map` → 404.
- `.pdb` files are not published to production (`DebugType=none` for Release publish of the API,
  or excluded from the image).

### 9. Misc
- Request body size limits (Kestrel 1 MB default; uploads endpoint-specific).
- `AllowedHosts` set to the real host in production.
- Data Protection keys persisted to a protected location (file system with ACL or DB) and
  encrypted at rest (DPAPI on Windows / certificate) — needed for antiforgery and Identity tokens.
- Account enumeration: login, password reset and lookup endpoints return uniform responses.
- Secrets scanning: add `gitleaks` config and a pre-commit hook suggestion.
- Error pages: ensure no Developer Exception Page outside Development.

## Deliverables
Code changes, `docs/SECURITY.md`, new tests, CI snippets.

## Acceptance criteria
- `docs/SECURITY.md` shows all 20 controls as ✅ with test references.
- Security headers verified by an integration test.
- The endpoint-policy reflection test and automated IDOR tests pass.
- Running OWASP ZAP baseline scan against the dev server yields no High findings (document how to run it).
