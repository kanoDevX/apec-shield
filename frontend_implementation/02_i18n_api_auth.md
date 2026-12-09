# Frontend Prompt 02 — i18n (EN/RU/KZ), API Client, Cookie Session, Login, MFA & Routing

## Role
Senior frontend engineer with security focus. Attach `PROJECT_SPEC.md` (§3, §8, §9, §10 #03 #09 #14)
and the code from frontend prompt 01. Backend auth endpoints are defined in backend prompt 03.

## Task

### 1. Internationalisation
- `i18next` with namespaces (`common`, `auth`, `admin`, `teacher`, `student`, `exam`, `errors`, `ai`).
  Languages: `en` (default/fallback), `ru`, `kk`. **All UI strings** go through `t()`; no
  hard-coded text. Provide complete translations for all three languages (natural Kazakh, not
  transliteration; Cyrillic script).
- Pluralisation rules for ru/kk (i18next handles CLDR plurals — verify keys `_one/_few/_many/_other`).
- Language source order: user profile `preferredLanguage` (after login) → stored choice → `en`.
  Changing language when logged in calls `PATCH /api/v1/auth/me/preferences`.
- `errors` namespace maps every backend `code` (e.g. `INVALID_CREDENTIALS`,
  `ATTEMPT_DEADLINE_PASSED`, `RATE_LIMITED`, `TEST_LOCKED_HAS_ATTEMPTS`) to a friendly message.
  Unknown code → generic message + `traceId` shown small for support.
- Date/number formatting via `Intl` with the active locale (`kk-KZ`, `ru-RU`, `en-GB`) and the
  college time zone `Asia/Almaty` from `/auth/me` config.
- Exam override: `useExamLanguage(test.language)` forces the exam page language (prompt 06)
  regardless of the user's choice and restores it afterwards.

### 2. API client (`src/lib/api.ts`)
- `fetch` wrapper: `credentials: 'same-origin'`, JSON, base `/api/v1`.
- **CSRF:** on app start call `GET /auth/csrf`; read the `XSRF-TOKEN` cookie and send it as
  `X-XSRF-TOKEN` on POST/PUT/PATCH/DELETE. Refresh it after login/logout.
- **Never** read, store or handle tokens in JS: access/refresh tokens are HttpOnly cookies. Do not
  use localStorage/sessionStorage/IndexedDB for anything sensitive (#14). Add an ESLint rule
  (`no-restricted-globals`/custom) that flags `localStorage` usage outside `lib/preferences.ts`.
- 401 handling: single-flight `POST /auth/refresh` then retry the original request once; if
  refresh fails → clear query cache → redirect to `/login?returnTo=` (validate `returnTo` is a
  relative in-app path to avoid open redirects).
- Parse RFC 9457 problem details into `ApiError { status, code, fieldErrors, traceId }`.
  React Hook Form integration maps `fieldErrors` to inputs.
- 429 → toast with `Retry-After` countdown.
- TanStack Query: sensible `staleTime`, no retries on 4xx, query keys factory per feature.
- Types: generate TS types from the backend OpenAPI document (`openapi-typescript`) into
  `src/lib/api-types.ts`; script `npm run gen:api`.

### 3. Auth screens (`AuthShell`)
- **Login:** username + password, show/hide password, Caps Lock warning, submit disabled while
  pending, generic error (`INVALID_CREDENTIALS`), lockout/429 messages. No "remember me" for
  students. Autocomplete attributes (`username`, `current-password`).
- **MFA verify:** 6-digit code input (paste support, auto-submit), "use recovery code" toggle.
- **MFA enrollment (staff):** render QR locally from `otpauthUri` with the `qrcode` package
  (never send the secret to any external QR service), show manual key, verify code, then show
  10 recovery codes once with "Download .txt" and "I saved them" checkbox before continuing.
- **Forced password change:** strength meter (zxcvbn-ts, localised hints), rules list,
  confirmation field.
- **First-run setup page** `/setup` (visible only if backend reports setup needed): bootstrap
  secret, admin username, full name, password.
- Logout everywhere in the user menu.

### 4. Routing & guards
- Routes per role: `/admin/*`, `/teacher/*`, `/student/*`, `/exam/:attemptId` (ExamShell),
  `/login`, `/mfa`, `/setup`, `/change-password`, `/403`, `/404`.
- `RequireAuth` + `RequireRole` guards using `GET /auth/me` (cached). Guards are **UX only**; the
  server enforces access. Redirect each role to its home after login.
- Lazy-load each role area (`React.lazy`) to keep the student bundle small and to avoid shipping
  teacher/admin code to students.
- Session expiry warning modal 1 min before refresh-token expiry for staff (extend session button).


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

**Motion zone:** showcase (login, MFA, setup) — one expressive effect per screen at most.
- **AuthShell layout** from R10 **layout only**: split screen, form on the right; left panel =
  brand panel with the animated shield logo, the college wordmark and one calm line of copy, on a
  lazy **Topography** (or **Dot Grid**) background in brand green/ink. No purple gradient, no
  social sign-in buttons. Background off under reduced motion and on weak devices
  (`hardwareConcurrency <= 4`); below 1024 px the left panel collapses to a header strip.
- Login heading: `useSplitHeading` once (words, `aria: "auto"`). Primary button = brand green;
  only one filled button per screen (Hallmark rule).
- **TOTP / recovery code input:** 6 cells in Noto Sans Mono, cells fade in one by one on first
  render; wrong code → `useShake` on the cell row, then focus the first cell.
- **Language switch:** headings swap via `useScrambleSwap` (≤ 300 ms, headings only, instant under
  reduced motion); body text swaps instantly.
- Recovery codes panel: Noto Sans Mono, 2 columns, copy/download buttons secondary.
- Session-expiry modal uses `--shadow-high` and the standard modal motion tokens.
- 21st.dev `sign-in` category may be browsed for ideas only (`design-factor/21st/README.md`).

## Acceptance criteria
- Full login → MFA → home flow works against the real backend for Admin, Teacher, Student.
- No token value is ever accessible from `document.cookie` (HttpOnly) or storage — Playwright check.
- Switching language re-renders all visible text; Kazakh glyphs display correctly.
- Every backend error code used so far has translations in en/ru/kk (unit test compares key sets
  across the three locale files and fails on missing keys).
