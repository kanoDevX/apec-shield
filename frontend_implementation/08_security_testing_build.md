# Frontend Prompt 08 — Frontend Security, Testing & Production Build

## Role
Frontend security & QA engineer. Attach `PROJECT_SPEC.md` (§10) and the full frontend code.

## Task

### 1. Security review checklist (produce `src/frontend/SECURITY-FRONTEND.md` with evidence)
- **#02 XSS:** search for `dangerouslySetInnerHTML`; every use must go through
  `sanitizeHtml()` (DOMPurify configured with the backend allowlist, `ALLOWED_URI_REGEXP` blocking
  `javascript:`/`data:` except images from `/api/v1/files/`). No `eval`, `new Function`, inline
  event handlers, or `innerHTML` assignments. ESLint rules: `react/no-danger` (warn with allowlist
  file), `no-eval`, `no-implied-eval`.
- **CSP compatibility:** app must run under the backend CSP (`script-src 'self'`, no inline
  scripts/styles). Vite production build must not inject inline scripts; verify `index.html`.
- **#14 storage:** no tokens/PII in localStorage/sessionStorage/IndexedDB; only theme and UI
  language preference. Automated test scans storage after the full e2e flow.
- **#03 CSRF:** all unsafe requests carry `X-XSRF-TOKEN` (unit test of the API client).
- **#13 secrets:** no API keys or secrets in the bundle. Only `VITE_*` variables that are public.
  CI step greps `dist/` for patterns (`sk-or-`, `Bearer `, `-----BEGIN`, long base64 strings).
- **#18 source maps:** `build.sourcemap: false`; CI fails if `dist/**/*.map` exists or if JS
  files contain `sourceMappingURL`.
- Open redirect: `returnTo` validation unit tests.
- Links: external links (if any) with `rel="noopener noreferrer"`.
- **#20 dependencies:** `npm ci` with lockfile, `npm audit --omit=dev --audit-level=high` in CI,
  Dependabot. Remove unused dependencies (`knip` or `depcheck`).
- Role separation: verify with the Vite bundle analyzer that the student/exam chunks do not
  include admin/teacher/AI modules.

### 2. Tests
- **Unit/component (Vitest + Testing Library + MSW):** API client (CSRF, refresh single-flight,
  problem parsing), i18n key parity test across en/ru/kk, question editors validation, exam guard
  hook (simulate visibilitychange/blur/fullscreenchange with fake timers), countdown with server
  offset, sanitizer against XSS vectors.
- **E2E (Playwright, Chromium + Firefox + WebKit):** flows from prompts 02–07 against the real
  backend in Docker (`deploy/docker-compose.yml`) with seeded test data; include all exam
  anti-cheat scenarios from prompt 06.
- **Accessibility:** `@axe-core/playwright` on main pages (login, teacher home, builder,
  results, exam) — no serious/critical violations.
- **Visual sanity:** screenshots of key pages in light/dark and in all three languages (long
  Kazakh/Russian strings must not break layouts).

### 3. Production build & delivery
- `npm run build` → output to the API `wwwroot` (or `dist/` copied in the Dockerfile stage).
- Long-term caching: hashed asset names; `index.html` served with `Cache-Control: no-cache`.
- Bundle budget: initial JS for the login/student path < 250 KB gzip; warn in CI if exceeded.
- GitHub Actions `.github/workflows/frontend.yml`: `npm ci` → lint → typecheck → unit tests →
  build → source-map/secret checks → `npm audit` → Playwright (on PR to main).

## Acceptance criteria
- `SECURITY-FRONTEND.md` lists every item with ✅ and the test/CI step proving it.
- CI pipeline green; `dist/` contains no `.map` files and no secrets.
- All Playwright suites pass in three browsers.
