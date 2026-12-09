# APEC Shield — frontend

React 19 + TypeScript + Vite 8 + Tailwind CSS v4 SPA for APEC Shield. Generated stage by stage from
`../frontend_implementation/` (prompts 01–12) with the design inputs in
`../frontend_implementation/design-factor/`.

## Run

```bash
npm ci
npm run dev        # http://localhost:5173, proxies /api and /hubs to https://localhost:7266
npm run build      # typecheck + build into ../apec-shield-backend/src/ApecShield.Api/wwwroot (no source maps)
npm run lint
npm test
```

- API target: `VITE_API_PROXY_TARGET` (see `.env.example`; put overrides in `.env.development.local`).
- Build output: `APEC_BUILD_OUT_DIR` overrides the default `wwwroot` path; `npm run build:local` writes to `dist/`.
- HTTPS dev server: put `dev-cert.pem` / `dev-key.pem` in `.cert/` (gitignored), see `vite.config.ts`.

## Security, tests and production build (prompt 08)

- Checklist with evidence: [SECURITY-FRONTEND.md](SECURITY-FRONTEND.md); design review: [DESIGN-REVIEW.md](DESIGN-REVIEW.md);
  licences: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
- `npm run check:build` (after `vite build`): no source maps or `sourceMappingURL`, no secrets, CSP-safe
  `index.html`, hashed asset names, role separation of the student/exam chunks, initial-JS budget (250 KB gzip).
  It reads `build-report/chunks.json`, written by the `apec-chunk-report` plugin in `vite.config.ts`.
- `npm run check:contrast`: token table (`design-factor/reference/README.md`) = `src/styles/index.css`, all text
  pairs ≥ 4.5:1. `npm run check:deps`: knip. `npm run audit:prod`: npm audit (high and above).
- Languages: only the user's language is fetched at start-up (`src/locales/<lang>/index.ts`, `ensureLanguage`);
  the test language is fetched on the pre-exam page. `teacher`, `admin` and `ai` texts are registered by
  `features/<area>/locales.ts` inside their chunks.
- The animated sign-in logo is `components/ui/AnimatedShieldMark.tsx`; `Logo.tsx` has no GSAP.
- Playwright runs in Chromium, Firefox and WebKit (`e2e/`): storage scan and CSP, axe (light/dark), reduced
  motion, light/dark × en/ru/kk screenshots. Accounts and ids come only from environment variables (CI secrets).
- CI: `.github/workflows/frontend.yml`. The API image (`backend.yml`) builds the SPA into `wwwroot` first; the
  API caches `/assets/*` for a year (immutable) and serves `index.html` with `no-cache`.

## Results, monitoring and statistics (prompt 07)

| Screen                                                                                  | Route                                   | Code                                            |
| --------------------------------------------------------------------------------------- | --------------------------------------- | ----------------------------------------------- |
| Results: KPI tiles, filters, sortable table, Excel/CSV export with a language selector  | `/teacher/tests/:testId/results`        | `src/features/results/ResultsPage.tsx`          |
| Attempt: score ring, restore / add time / end, timeline, timing chart, visits, grading  | `/teacher/attempts/:attemptId`          | `src/features/results/AttemptDetailPage.tsx`    |
| Live monitor over `/hubs/monitor` (`JoinTest`, re-joins after reconnect)                | `/teacher/tests/:testId/live`           | `src/features/results/LiveMonitorPage.tsx`      |
| Test statistics: histogram, spread, pass rate, question analysis, answer options        | `/teacher/tests/:testId/statistics`     | `src/features/results/StatisticsPage.tsx`       |
| Module statistics: tests, student × test heatmap (from the gradebook), students at risk | `/teacher/modules/:moduleId/statistics` | `src/features/results/ModuleStatisticsPage.tsx` |

- Restore needs a reason of 10–500 characters; add time / end need 5+. The dialog previews the minutes
  the student will have.
- Every chart has a "Show as table" switch. Colours come from CSS variables (dark mode follows), and the
  meaning is also given by icons and text. Charts animate only on the first render.
- Monitor tiles use `content-visibility: auto` and `memo`, so a class of ~300 stays smooth. A violation
  tints the tile once (no loop; static border with reduced motion). Sound is off by default.
- The export file name comes from `Content-Disposition` (`filename*` UTF-8 first), see `src/lib/download.ts`.
- The student result page shows "your answer", the correct answer and the explanation when review is allowed
  (`src/features/student/review.ts`). It does not import teacher, results or AI code.
- Backend gaps: result rows have no group (no group filter), statistics have only the average duration
  (no duration histogram).

## Student area and exam lockdown (prompt 06)

| Screen                                                        | Route                                 | Code                                   |
| ------------------------------------------------------------- | ------------------------------------- | -------------------------------------- |
| My tests: KPI tiles, cards by module with state and countdown | `/student`                            | `src/features/student/StudentArea.tsx` |
| Pre-exam: rules, system check, access code, Start             | `/student/tests/:testId`              | `PreExamPage.tsx`, `systemCheck.ts`    |
| Result (shaped by ResultVisibility)                           | `/student/attempts/:attemptId/result` | `ResultPage.tsx`                       |
| Profile: language, change password                            | `/student/profile`                    | `ProfilePage.tsx`                      |
| Exam page (ExamShell, no links)                               | `/exam/:attemptId`                    | `src/features/exam/`                   |

- The browser detects and reports, the server decides. `useExamGuard` watches visibility, focus (blur tolerance),
  fullscreen, page unload (`sendBeacon`), second tabs (BroadcastChannel + Web Locks), extra displays, blocked
  shortcuts, clipboard and a DevTools heuristic (log only). Reports go through the hub, with REST as fallback.
- `useExamHub`: `/hubs/exam`, reconnect [0, 1, 2, 5 s], heartbeat, server pushes (terminated, warning, time
  adjusted, force submit, question expired, session paused).
- Questions render only in fullscreen and while the page is visible; otherwise a blocking screen is shown.
- Timer: `deadlineAt − serverNow()`, where `serverNow()` runs on `performance.now()` from the last
  `X-Server-Time`, so changing the PC clock does nothing.
- Answers: `useAnswerOutbox` (500 ms debounce, latest wins, retry 1/2/5 s, warning after 30 s of failures).
- Nothing about the attempt is stored in browser storage; exam queries use `gcTime: 0` and are removed on exit.
- E2E (`e2e/exam-lockdown.spec.ts`): `E2E_STUDENT_USER`, `E2E_STUDENT_PASSWORD`, `E2E_EXAM_TEST_IDS` (4 ids).

## AI import and integrity (prompt 05)

| Screen                                                      | Route                                    | Code                                       |
| ----------------------------------------------------------- | ---------------------------------------- | ------------------------------------------ |
| Import with AI: upload → progress → review → insert         | `/teacher/tests/:testId/import`          | `src/features/ai/import/`                  |
| Class integrity: suspicious pairs + side-by-side comparison | `/teacher/tests/:testId/integrity`       | `src/features/ai/integrity/CohortPage.tsx` |
| Attempt integrity panel (until the prompt 07 detail page)   | `/teacher/attempts/:attemptId/integrity` | `IntegrityPanel.tsx` (reusable component)  |

- AI output is untrusted: `parseImportDraft` / `parseSignals` / `parsePairs` keep only known fields, question text
  goes through `safeQuestionHtml` (escape or the DOMPurify allow-list), options and summaries are plain text.
- Review cards reuse the builder editors (`TypeEditor`). "Insert N questions" stays disabled while an included
  question has a missing answer, an unconfirmed AI suggestion or invalid fields; the reason is shown next to it.
- Job progress: `useJobPolling` (2 s, ×1.5 back-off to 10 s, gives up after 5 min with "Keep waiting").
- Student isolation: AI code and the `ai` texts load only in teacher route chunks (`features/ai/locales.ts`
  registers the namespace). Unit tests check the router and imports; `e2e/student-no-ai.spec.ts` checks the
  real build (403 and no AI chunk requested). E2E variables: `E2E_STUDENT_USER`, `E2E_STUDENT_PASSWORD`,
  `E2E_DRAFT_TEST_ID`.

## Teacher area and test builder (prompt 04)

| Screen                                         | Route                            | Code                                   |
| ---------------------------------------------- | -------------------------------- | -------------------------------------- |
| My modules + "Today" panel                     | `/teacher`                       | `src/features/teacher/TeacherHome.tsx` |
| Module: Tests / Students / Results / Settings  | `/teacher/modules/:moduleId`     | `src/features/teacher/ModulePage.tsx`  |
| Test builder (questions, settings drawer)      | `/teacher/tests/:testId/edit`    | `src/features/teacher/builder/`        |
| Preview in the test language, nothing recorded | `/teacher/tests/:testId/preview` | `src/features/teacher/PreviewPage.tsx` |

- Autosave: `builder/useAutosave.ts` (800 ms debounce, saves never overlap). A 409 opens Reload / Overwrite;
  nothing more is sent until the teacher chooses.
- Rich text: `components/editor/RichTextEditor.tsx` + `lib/sanitize.ts` (DOMPurify with the same allow-list as
  the backend sanitizer). Answer options are plain text and are HTML-escaped on save.
- Question rules are mirrored client-side in `builder/questionModel.ts` (`validateDraft`) so problems show
  before a request; the server stays the authority (publish checklist links to `questions[i]`).
- The student renderer `features/exam/questions/QuestionView.tsx` is shared by the preview and the exam.
- "Import with AI" is a disabled placeholder until prompt 05.
- Backend additions used here: `GET /tests/today`, `GET /modules/{id}/tests/progress`, `dryRun` on group sync.
- E2E: `npm run e2e` (Playwright). Browsers are not installed by default: `npx playwright install chromium`,
  then run with `E2E_TEACHER_USER` / `E2E_TEACHER_PASSWORD` set (and `E2E_BASE_URL` if not
  `https://localhost:5173`). Without the variables the spec is skipped.

## Admin panel (prompt 03)

| Screen          | Route                 | Notes                                                                                                                |
| --------------- | --------------------- | -------------------------------------------------------------------------------------------------------------------- |
| Overview        | `/admin`              | KPI tiles (`useCountTo`), "Today" cards, quick actions                                                               |
| Users           | `/admin/users`        | Teachers / Students tabs, search, filters (group, active, locked), sort, bulk (de)activate, row details with actions |
| Import students | `/admin/users/import` | Template → upload (≤ 2 MB) → dry run → confirm → one-time slip link (10 min)                                         |
| Groups          | `/admin/groups`       | Create/edit/archive; expanded row: members, add (combobox), remove                                                   |
| Modules         | `/admin/modules`      | Read-only list of all modules; ownership transfer with a reason                                                      |
| Audit log       | `/admin/audit`        | Filters (who, action, dates), JSON details drawer, server-side CSV export                                            |

- There is no UI path that creates an Admin (the account type select offers Teacher and Student only).
- Temporary passwords (create, reset) live only in the page state of the credentials panel: the mutations use
  `gcTime: 0` and are reset right away, so the password never sits in the React Query cache. A test checks this.
- Audit action labels: `admin:audit.actions.*`; `npm run codes:extract` also writes
  `src/locales/backend-audit-actions.json` and a test fails when an action has no label in en/ru/kk.
- Credential slips are rendered by the backend (A4, 8 cards per sheet, cut lines) and downloaded once.

## API, auth and i18n (prompt 02)

| Area                                                                                                                          | Where                                                                       |
| ----------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------- |
| Fetch wrapper: CSRF double-submit, single-flight refresh on 401, RFC 9457 → `ApiError`, `Retry-After`, `X-Server-Time` offset | `src/lib/api.ts`, `src/lib/server-clock.ts`                                 |
| Error texts for every backend code (en/ru/kk)                                                                                 | `src/locales/*/errors.json`, list in `src/locales/backend-error-codes.json` |
| Auth API + hooks, routing helpers, guards                                                                                     | `src/features/auth/`                                                        |
| Pages: `/login`, `/mfa`, `/mfa/enroll`, `/change-password`, `/setup`, `/403`, 404                                             | `src/features/auth/pages/`, `src/features/errors/`                          |
| Role areas (lazy chunks): `/admin`, `/teacher`, `/student`, `/exam/:attemptId`                                                | `src/features/{admin,teacher,student,exam}/`                                |
| Open-redirect guard for `returnTo`                                                                                            | `src/lib/safe-redirect.ts`                                                  |

- Tokens are HttpOnly cookies; JS only ever sees the `XSRF-TOKEN` request token.
- Language order: profile `preferredLanguage` (after sign-in) → stored choice → `en`. Switching while
  signed in also calls `PATCH /auth/me/preferences`. `useExamLanguage()` forces the test language.
- The staff session warning mirrors the backend default `Auth:StaffRefreshDays` = 7 (`src/features/auth/session.ts`).
- Backend codes: `npm run codes:extract` re-reads `../apec-shield-backend`; a unit test fails when a code has
  no text in en/ru/kk.
- API types: `npm run fetch:api` (backend running in Development; TLS is verified, so trust the ASP.NET dev
  certificate first: `dotnet dev-certs https --trust`), then `npm run gen:api`. Auth responses are typed by hand
  in `src/features/auth/api.ts` because the minimal-API results have no response schema in the document.
- The design-system demo moved to `/demo` and `/demo/auth` (development builds only).

## Design system (prompt 01)

| Area                                                                | Where                               |
| ------------------------------------------------------------------- | ----------------------------------- |
| Brand tokens (college green `#006837`, ink `#111412`, light + dark) | `src/styles/index.css`              |
| Motion & shadow tokens (Astryx scale), reduced motion, exam rule    | `src/styles/motion.css`             |
| Fonts: Noto Sans + Noto Sans Mono, self-hosted, with Kazakh letters | `src/styles/fonts.ts`               |
| GSAP setup and recipes (`useCountTo`, `useShake`, `useFlipList`, …) | `src/lib/motion/`                   |
| Components (Button … ThemeToggle)                                   | `src/components/ui/`                |
| Shells: `AppShell`, `ExamShell`, `AuthShell`                        | `src/components/layout/`            |
| Demo of every component                                             | `/demo` and `/demo/auth` (dev only) |

Rules that the code relies on:

- Web storage is used only by `src/lib/preferences.ts` (theme, language, cookie notice). ESLint blocks
  `localStorage` / `sessionStorage` / `indexedDB` everywhere else.
- Every status is colour + icon + text (`Badge`, `StatusBadge`, `RiskBadge`).
- GSAP plugins other than CustomEase/CustomWiggle register in the module that uses them, so the
  exam and login chunks do not carry them.
- `ExamShell` sets `data-shell="exam"`: all CSS animations stop except the question fade.
- The logo paths in `src/components/ui/Logo.tsx` are a tracing of the college shield; replace them
  with the official vector when available (keep the viewBox).
