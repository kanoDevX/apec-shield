# APEC Shield — Web client

Single-page application for administrators, teachers and students of APEC Shield, the college's online testing
platform. Built with React 19, TypeScript, Vite 8 and Tailwind CSS v4. The production build is served by the
ASP.NET Core API from its `wwwroot` folder.

## Features

| Area            | What it does                                                                                                                                                                                                                                                                                                                                                 |
| --------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| **Sign-in**     | Password + TOTP (MFA) with recovery codes, forced password change, first-run admin setup, session warnings.                                                                                                                                                                                                                                                  |
| **Admin**       | Dashboard, users (teachers / students), bulk student import with printable credential slips, groups, modules, audit log, system settings (college details, grading scale, calendar, networks, retention, e-mail, AI, feature flags), privacy and legal documents, data requests, guardian consents.                                                          |
| **Teacher**     | Modules and co-teachers, test builder with autosave (10 question types, calculated questions, per-question timers), question bank with draw rules, AI-assisted import / generation / translation / quality review, classroom sessions with rotating PIN, live monitor, results, statistics, gradebook, appeals, essay grading queue, official PDF documents. |
| **Student**     | My tests, pre-exam system check, the exam runner, results with review, grades, appeals, practice tests, profile with privacy self-service.                                                                                                                                                                                                                   |
| **Exam runner** | Fullscreen-only rendering, server-driven timer, debounced answer outbox with retries, integrity events reported over SignalR (tab switch, focus loss, fullscreen exit, second tab, extra display, blocked shortcuts). The browser detects and reports; the server decides.                                                                                   |
| **Public**      | Privacy policy, terms, cookie policy with the live cookie registry, about page, third-party licences, document QR verification, e-mail unsubscribe.                                                                                                                                                                                                          |

Everything is available in **English, Russian and Kazakh**, in light, dark and high-contrast themes.

## Tech stack

- React 19, React Router 7 (lazy route chunks per role), TanStack Query, React Hook Form + zod
- Tailwind CSS v4 with design tokens, GSAP for motion, Recharts for charts, dnd-kit for ordering
- i18next with per-feature namespaces, loaded on demand
- `@microsoft/signalr` for the exam, monitor and notification hubs
- DOMPurify for every piece of rich text
- Vitest + Testing Library, Playwright + axe-core

## Getting started

Requirements: Node.js 22+, and the API running locally (see `../apec-shield-backend/README.md`).

```bash
npm ci
npm run dev          # http://localhost:5173, proxies /api and /hubs to the API
```

| Variable                | Purpose                                                                                                      |
| ----------------------- | ------------------------------------------------------------------------------------------------------------ |
| `VITE_API_PROXY_TARGET` | API address for the dev proxy (default `https://localhost:7266`). Put overrides in `.env.development.local`. |
| `APEC_BUILD_OUT_DIR`    | Overrides the build output folder (default: the API's `wwwroot`).                                            |

For an HTTPS dev server put `dev-cert.pem` / `dev-key.pem` in `.cert/` (git-ignored); see `vite.config.ts`.

## Scripts

| Command                                     | Description                                                                                                                 |
| ------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------- |
| `npm run dev`                               | Development server with hot reload                                                                                          |
| `npm run build`                             | Type-check and build into `../apec-shield-backend/src/ApecShield.Api/wwwroot` (no source maps)                              |
| `npm run build:local`                       | Same, into `dist/`                                                                                                          |
| `npm run lint` / `npm run format:check`     | ESLint (zero warnings) / Prettier                                                                                           |
| `npm test`                                  | Unit and component tests (Vitest)                                                                                           |
| `npm run e2e`                               | Playwright end-to-end tests                                                                                                 |
| `npm run check:build`                       | Build checks: no source maps or secrets, CSP-safe `index.html`, hashed assets, role separation of chunks, initial-JS budget |
| `npm run check:contrast`                    | WCAG AA contrast of every colour pair; token table in sync with the CSS                                                     |
| `npm run check:copy`                        | No over-promising wording in any locale                                                                                     |
| `npm run check:deps` / `npm run audit:prod` | Unused dependencies (knip) / `npm audit` for production packages                                                            |
| `npm run fetch:api` → `npm run gen:api`     | Refresh `openapi/v1.json` from a running API and regenerate `src/lib/api-types.ts`                                          |
| `npm run codes:extract`                     | Re-read backend error codes and audit actions; tests fail when one has no text in en/ru/kk                                  |

## Project structure

```
src/
  app/            router, providers, app shell wiring
  components/     shared UI (ui/), layouts (layout/), rich-text editor, decorative effects (fx/)
  features/       one folder per area: auth, admin, teacher, bank, ai, sessions, exam, results,
                  records (gradebook, documents, appeals), student, notifications, settings, legal, errors
  lib/            API client, i18n, sanitising, preferences, server clock, motion helpers
  locales/        en / ru / kk JSON per namespace
  styles/         tokens, motion, fonts
e2e/              Playwright specs (mocked API and real backend)
scripts/          build, contrast, copy and API helper scripts
docs/             accessibility, design tokens, UX copy rules
```

## End-to-end tests

Mocked specs (`*-mocked.spec.ts`) need only the dev server:

```bash
npx playwright install chromium
E2E_BASE_URL=http://localhost:5173 npx playwright test legal-mocked --project=chromium
```

Specs against a real backend read accounts and ids from environment variables (`E2E_TEACHER_USER`,
`E2E_STUDENT_USER`, `E2E_ADMIN_USER` with their `_PASSWORD`, `E2E_EXAM_TEST_IDS`, …) and are skipped without them.

## Security

- Auth tokens live only in HttpOnly cookies; JavaScript sees only the CSRF request token.
- Web storage is used only by `src/lib/preferences.ts` (theme, language, cookie notice, exam reading settings);
  ESLint blocks it everywhere else. Nothing about an attempt is stored in the browser.
- All rich text passes through DOMPurify allow-lists that mirror the backend sanitisers.
- AI output is treated as untrusted input: only known fields are kept, text is escaped or sanitised.
- Student and exam chunks never load teacher, admin or AI code.

Details: [SECURITY-FRONTEND.md](SECURITY-FRONTEND.md).

## Documentation

- [docs/ACCESSIBILITY.md](docs/ACCESSIBILITY.md) — WCAG 2.2 AA conformance notes and the reduced-motion inventory
- [docs/DESIGN_TOKENS.md](docs/DESIGN_TOKENS.md) — brand colours and contrast
- [docs/UX_COPY_RULES.md](docs/UX_COPY_RULES.md) — wording rules for every screen
- [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) — licences of bundled packages
