# APEC Shield — Engineering Standards

> Attach this file together with `PROJECT_SPEC.md` to **every** generation prompt. Code must look
> like it came from a mature product company: consistent, boring-in-a-good-way, well tested,
> documented, observable and secure by default. If a prompt conflicts with this file, this file wins
> on *style and process*; `PROJECT_SPEC.md` wins on *behaviour*.

---

## 1. Universal principles
1. **Readability over cleverness.** Code is read 10× more than written. Small functions (≤ 40
   lines), small files (≤ 400 lines), one responsibility per class/module.
2. **Explicit boundaries.** UI ↔ API ↔ application ↔ domain ↔ infrastructure. No layer skipping.
3. **Make illegal states unrepresentable.** Strong types, enums, value objects, discriminated
   unions; no "stringly-typed" status fields in code.
4. **Fail fast, fail loud, fail safe.** Validate at the edge, throw on invariant violations, and
   default to *deny* for security decisions.
5. **No magic numbers/strings.** Constants, options classes, or settings.
6. **Every behaviour has a test.** Bug fix = failing test first.
7. **Nothing secret in git.** Ever. Placeholders only (`.env.example`).
8. **Same name everywhere.** A concept keeps one name in DB, C#, TypeScript, Python, UI and docs
   (`Attempt`, never "session"/"try"/"exam run" elsewhere). Glossary = `PROJECT_SPEC.md §4`.
9. **Boy-scout rule** — leave code cleaner, but refactors go in separate commits from features.
10. **Docs as code** — README per project, ADRs for decisions, OpenAPI as the API contract.

## 2. Repository & process
- **Monorepo** `apec-shield/` with `src/backend`, `src/frontend`, `src/ai-service`, `tests`, `deploy`,
  `docs` (`docs/adr`, `docs/SECURITY.md`, `docs/OPERATIONS.md`, `docs/INTEGRITY_MODEL.md`).
- **Branching:** trunk-based. `main` is always releasable and protected (PR + 1 review + green CI).
  Branches: `feat/<scope>-<short>`, `fix/…`, `chore/…`, `docs/…`, `refactor/…`, `test/…`.
- **Commits:** [Conventional Commits](https://www.conventionalcommits.org) —
  `feat(exam): end attempt on fullscreen exit`. Scopes: `auth, admin, modules, tests, questions,
  bank, exam, results, gradebook, ai, infra, ui, i18n, deps`. Imperative mood, ≤ 72 chars subject.
- **Pull requests:** template with *What / Why / How tested / Screenshots / Security impact /
  Migration notes*; ≤ 400 changed lines where possible; draft PRs early.
- **CODEOWNERS:** backend, frontend, ai-service, deploy, `docs/SECURITY.md` (security reviewer).
- **Versioning:** SemVer for the product (`v1.4.0`), tags + `CHANGELOG.md` generated from commits
  (release-please or git-cliff).
- **ADRs** (`docs/adr/NNNN-title.md`, MADR template): record every significant choice
  (e.g. *0001 – Cookies instead of bearer tokens*, *0002 – SQL Server RLS as defence in depth*,
  *0003 – No Safe Exam Browser*, *0004 – Deterministic integrity scoring, LLM only for text*).
- **Definition of Done:** code + tests + docs updated + i18n keys in en/ru/kk + OpenAPI updated +
  telemetry (logs/metrics) + security checklist reviewed + feature flag (if risky) + PR approved.
- **Code review checklist:** correctness, authorization & ownership checks, input validation,
  error codes, logging without secrets, tests, naming, performance (N+1, indexes), accessibility,
  translations.

## 3. API design guide
- REST, resource-oriented, plural nouns: `/api/v1/tests/{testId}/questions`. Actions that are not
  CRUD use sub-resources with verbs: `POST /tests/{id}/publish`.
- JSON camelCase; ISO-8601 UTC timestamps (`2026-12-03T09:15:00Z`); GUIDs as strings; enums as
  PascalCase strings.
- Errors: RFC 9457 Problem Details + stable `code` (UPPER_SNAKE). Codes are part of the public
  contract: never rename, only add. Catalogue in `docs/ERROR_CODES.md`.
- Pagination `page`, `pageSize` (≤ 100), response `{items, page, pageSize, totalCount}`;
  filtering via explicit query params; sorting `sort=field,-other`.
- Idempotency: PUT is idempotent; for POSTs that create jobs accept `Idempotency-Key` header.
- Concurrency: `rowVersion` (ETag/If-Match semantics) → 409 `CONCURRENCY_CONFLICT`.
- Breaking changes → `/api/v2`. Deprecations announced with `Deprecation`/`Sunset` headers.
- OpenAPI document is generated and **committed** (`docs/openapi.json`); CI diffs it
  (oasdiff) to catch accidental breaking changes. Frontend types are generated from it.

## 4. C# / .NET standards
- .NET 10, C# latest, `Nullable` enabled, `TreatWarningsAsErrors`, analyzers:
  `Microsoft.CodeAnalysis.NetAnalyzers` (AnalysisLevel latest-recommended),
  `SonarAnalyzer.CSharp`, `Meziantou.Analyzer`. Formatting: `dotnet format` + `.editorconfig`
  (file-scoped namespaces, `var` when obvious, braces always, 4 spaces, 120 cols).
- Naming: `PascalCase` types/methods/properties, `camelCase` locals/params, `_camelCase` private
  fields, `I` prefix for interfaces, `Async` suffix for async methods, no Hungarian notation.
- **Architecture:** Clean Architecture + vertical slices inside Application
  (`Features/Exams/StartAttempt/StartAttemptCommand.cs`, `…Handler.cs`, `…Validator.cs`,
  `…Response.cs`). Handlers are plain classes resolved from DI (no MediatR).
- Domain: rich entities with private setters, factory methods, domain events
  (`AttemptTerminated`), value objects as `readonly record struct` (`Percent`, `Points`, `LanguageCode`).
- Errors: `Result<T>`/`Error` for expected failures; exceptions only for truly exceptional cases.
- Async all the way, `CancellationToken` on every async API, never `.Result`/`.Wait()`.
- EF Core: `AsNoTracking` for reads, projections with `Select` to DTOs, no lazy loading, explicit
  `Include` only when needed, compiled queries for hot paths (answer save, heartbeat).
- DI lifetimes reviewed (no scoped in singleton). Options pattern with validation.
- XML doc comments on all public types/members in Application & Domain. `<summary>` explains *why*.
- Logging: `LoggerMessage` source-generated methods (`Log.AttemptTerminated(logger, attemptId, type)`),
  structured properties, event ids grouped by feature.
- Tests: xUnit, `Shouldly`, `NSubstitute` (BSD), Testcontainers, `FakeTimeProvider`; naming
  `Method_State_ExpectedResult`; Arrange-Act-Assert; one behaviour per test.

## 5. TypeScript / React standards
- TypeScript `strict`, no `any` (use `unknown` + narrowing), no non-null assertions except tests.
- ESLint flat config: `typescript-eslint` strict-type-checked, `eslint-plugin-react`,
  `react-hooks`, `jsx-a11y`, `import` (ordering), `unicorn` (selected rules); Prettier (single
  quotes, trailing commas, 100 cols). Husky + lint-staged pre-commit.
- **Feature-sliced structure:** `features/<feature>/{api,components,hooks,model,routes,__tests__}`;
  shared UI in `components/ui`; no cross-feature deep imports (enforce with ESLint boundaries).
- Components: function components, named exports, props interface `XxxProps`, ≤ 150 lines;
  presentational vs container split; no business logic in JSX.
- State: server state = TanStack Query only; form state = React Hook Form + zod; UI state =
  local `useState`/`useReducer`; global client state only if unavoidable (small Zustand store).
- Data fetching through generated API types; query keys from a factory; mutations invalidate
  precise keys.
- Styling: Tailwind v4 utilities + design tokens; `cn()` helper (`clsx` + `tailwind-merge`);
  variants with `class-variance-authority`; no inline style objects except dynamic values.
- Accessibility is a requirement: semantic HTML, labels, focus management, `aria-live` for async
  status, colour contrast AA, keyboard paths tested.
- **Storybook** for `components/ui` and key feature components with a11y addon; visual
  regression via Playwright screenshots or Chromatic (optional).
- Tests: Vitest + Testing Library (test behaviour, not implementation), MSW for network,
  Playwright for e2e with page objects.
- i18n: every string through `t('namespace:key')`; keys are dot-separated `feature.screen.element`;
  no string concatenation for sentences (use interpolation).

## 6. Python standards (AI service)
- Python 3.12, `uv`, `ruff` (lint + format, rule sets E,F,I,B,UP,S,SIM,RUF,ASYNC), `mypy --strict`.
- Packages by feature (`importer/`, `integrity/`, `llm/`); pure functions for algorithms; I/O at
  the edges; dependency injection via FastAPI `Depends`.
- Pydantic v2 models for every boundary (`extra="forbid"`), `Annotated` constraints.
- Docstrings (Google style) on public functions, type hints everywhere, no bare `except`.
- Tests: pytest, `pytest-asyncio`, `respx`, `hypothesis`; fixtures in `tests/fixtures`.

## 7. Observability standards
- **OpenTelemetry** in all three services: traces (HTTP, SQL, SignalR, outbound HTTP, AI jobs),
  metrics, logs correlated by `traceId` (W3C `traceparent` propagated API → AI service).
- Standard metrics: request rate/latency/errors per route; business metrics
  `apec_attempts_active`, `apec_attempts_terminated_total{reason}`, `apec_violations_total{type}`,
  `apec_answer_save_duration_ms`, `apec_ai_jobs_total{type,status}`, `apec_llm_requests_total{model,status}`,
  `apec_llm_daily_budget_remaining`.
- Dashboards + alerts defined as code (`deploy/observability/`).
- SLOs: answer save p95 < 300 ms, exam page availability 99.9 % during exam windows, AI import
  p90 < 90 s.

## 8. Security standards (summary — full list in `PROJECT_SPEC.md §10`)
Secure defaults, least privilege, deny by default, validate input / encode output, no secrets
in code or logs, dependency scanning, threat model per feature (STRIDE notes in the PR for
security-relevant changes), security tests for every endpoint (authz + IDOR).

## 9. Performance & scalability budgets
- 300 concurrent exam takers on one API instance; horizontal scale ready (SignalR backplane via
  Redis, distributed cache interface, no in-memory state that cannot be moved).
- DB: every query in a hot path has a supporting index; no N+1 (EF Core logging check in tests).
- Frontend: initial JS < 250 KB gzip on student path; LCP < 2.5 s on a college PC; exam
  interactions < 100 ms.
