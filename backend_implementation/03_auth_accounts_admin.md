# Backend Prompt 03 — Authentication, MFA, Accounts & Admin Panel API

## Role
Senior .NET security engineer. Attach `PROJECT_SPEC.md` (§3, §8, §10 #03 #07 #08 #09 #10 #12 #14 #15)
and code from prompts 01–02.

## Task
Implement login, session management, MFA, the single-admin bootstrap, and all Admin endpoints.

### 1. Identity configuration
- `AddIdentityCore<AppUser>()` + roles + EF stores + `AddSignInManager()` + token providers.
- Password policy: min length 10, require 3 of 4 character classes, reject the top common
  passwords (embed a list of ~10 000 common passwords as a resource) and passwords containing the
  user name or full name.
- `PasswordHasherOptions.IterationCount = 600_000` (PBKDF2-HMAC-SHA512). Rehash on login if the
  stored hash uses fewer iterations.
- Lockout: 5 failures → 15 minutes, enabled for all users. Generic error message for wrong
  user/password/locked/inactive: `INVALID_CREDENTIALS` (no user enumeration). Constant-time-ish:
  run the hasher even when the user does not exist.

### 2. Tokens in HttpOnly cookies (never in JSON bodies, never localStorage)
- Access token: JWT, HS256 with ≥ 256-bit key from config, lifetime 10 min, claims `sub`, `role`,
  `lang`, `sstamp` (security stamp), `jti`. Validate issuer, audience, lifetime, signing key,
  `ValidAlgorithms = [HS256]`, `ClockSkew = 30s`. Support `kid` for key rotation (current + previous key).
- Cookie `as_access`: HttpOnly, Secure, SameSite=Strict, Path=/, no Domain.
  `JwtBearerEvents.OnMessageReceived` reads the token from the cookie.
- Refresh token: 256-bit random, stored **hashed** (SHA-256) in `RefreshToken`, lifetime 12 h
  for students, 7 days for staff (sliding up to 30 days absolute). Cookie `as_refresh`
  HttpOnly, Secure, SameSite=Strict, **Path=/api/v1/auth**.
- **Rotation + reuse detection:** every refresh issues a new token in the same `FamilyId` and
  revokes the old one; presenting a revoked token revokes the whole family and audits
  `REFRESH_TOKEN_REUSE`.
- Security stamp check on refresh; password change/reset/deactivation → stamp update → all
  sessions invalid.
- Logout revokes the family and clears cookies.

### 3. CSRF
- `AddAntiforgery(o => { o.HeaderName = "X-XSRF-TOKEN"; o.Cookie.Name = "as_csrf_c"; SameSite=Strict; Secure })`.
- `GET /api/v1/auth/csrf` returns the request token in a **readable** cookie `XSRF-TOKEN`
  (not HttpOnly — the SPA copies it into the header). Validate antiforgery on **all** unsafe
  methods (POST/PUT/PATCH/DELETE) via an endpoint filter, except the HMAC-signed internal callback.

### 4. Login flow
```
POST /auth/login {userName, password}
  → 200 {status:"Ok", user} + cookies                        (student without MFA)
  → 200 {status:"MfaRequired", mfaTicket}                     (cookie as_mfa: short-lived 5 min, HttpOnly)
  → 200 {status:"MfaEnrollmentRequired"}                      (staff without MFA yet — limited session that can only enroll)
  → 200 {status:"PasswordChangeRequired"}                     (MustChangePassword — limited session that can only change password)
POST /auth/mfa/verify {code | recoveryCode}
POST /auth/mfa/setup   → {sharedKey, otpauthUri}  (frontend renders QR locally; never via third-party QR service)
POST /auth/mfa/enable {code} → {recoveryCodes[10]} (shown once, stored hashed)
POST /auth/change-password {currentPassword, newPassword}
POST /auth/refresh ; POST /auth/logout
GET  /auth/me → {user (id, fullName, userName, role, preferredLanguage, mfaEnabled), college: {name, timeZone}}
PATCH /auth/me/preferences {preferredLanguage}
```
- Limited sessions use a claim `scope=password_change|mfa_enroll` and a policy that allows only
  the corresponding endpoints.
- **MFA is mandatory for Admin and Teacher** (enforced by policy on every staff endpoint).
- TOTP: 6 digits, 30 s step, ±1 step window, prevent code reuse within its window.
- Rate limits (named policies): `login` 5/min per (IP + normalized userName) and 20/min per IP;
  `mfa` 5/min per user; responses 429 with `Retry-After`.
- Audit: login success/failure (no password), lockout, MFA enable/disable, password change, refresh reuse.

### 5. Single Admin bootstrap (no default credentials)
- `GET /api/v1/setup/status` → `{setupRequired: bool}` (anonymous; the SPA shows `/setup` only when true).
- If no Admin exists: `POST /api/v1/setup/admin {bootstrapSecret, userName, fullName, password}`
  is enabled. `bootstrapSecret` must equal `Bootstrap:AdminSecret` from env (≥ 32 chars,
  compared in constant time). After success the endpoint is permanently disabled (returns 404)
  and MFA enrollment is forced at first login. Log a warning at startup while no admin exists.
- There is no API to create another Admin or change a user's role to Admin. A DB unique
  filtered index / check guarantees at most one active Admin.

### 6. Admin endpoints (`/api/v1/admin`, policy `AdminOnly` + MFA)
- Users: list (filter by role, group, active, search; paginated), get, create Teacher/Student
  (`userName` auto-suggested from name with transliteration Kazakh/Russian → Latin, editable),
  update (FullName, PreferredLanguage, group), deactivate/reactivate, **reset password**
  (generates random temp password, `MustChangePassword=true`, revokes sessions; returns the temp
  password **once**), unlock, reset MFA (for teachers who lost their phone; audited, requires a
  reason).
- **Bulk import students**: upload CSV/XLSX (`FullName, Group, PreferredLanguage?`) → dry-run
  validation report (row errors) → confirm → creates accounts with temp passwords → returns a
  one-time **credential slip PDF/HTML** (login, temp password, platform URL; in the chosen
  language). Temp passwords are never stored in plaintext; the slip download link expires
  after 10 minutes and works once. Apply the file-upload rules from spec §10 #04.
- Groups: CRUD, add/remove members, archive.
- Audit log: paginated, filter by actor/action/date; read-only.
- Transfer module ownership `POST /admin/modules/{id}/transfer {newTeacherId, reason}`.
- Health/overview: counts of users, active attempts, AI job queue status (no secrets).

## Deliverables
Controllers/endpoints, application services, validators, rate-limit policies, auth middleware/events,
common-password resource, unit + integration tests.

## Acceptance criteria
- Tokens never appear in any response body; cookies have HttpOnly/Secure/SameSite=Strict flags.
- POST without a valid `X-XSRF-TOKEN` → 400/403.
- 6th wrong password within a minute → 429; after 5 failures account locked.
- Refresh-token reuse revokes the family (integration test).
- Teacher without MFA cannot call any teacher endpoint except MFA enrollment.
- Second admin cannot be created by any endpoint; bootstrap endpoint returns 404 after first use.
- Bulk import of 200 students completes < 5 s and produces a slip that can be downloaded only once.
