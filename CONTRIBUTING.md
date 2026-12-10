# Contributing to APEC Shield

## Workflow

- `main` is always releasable. Work on a branch named `feat/<scope>-<short>`, `fix/…`, `docs/…`, `refactor/…`,
  `test/…` or `chore/…` and open a pull request; CI must be green before merging.
- Commit messages follow [Conventional Commits](https://www.conventionalcommits.org), e.g.
  `feat(exam): end attempt on fullscreen exit`. Imperative mood, subject ≤ 72 characters.
- Keep refactors in separate commits from features. A bug fix starts with a failing test.
- Never commit secrets: use `dotnet user-secrets`, `.env` files (git-ignored) and the `*.example` templates.
  The pre-commit hook and CI run gitleaks.

## Definition of done

Code and tests, documentation updated, user-facing text in **en, ru and kk**, OpenAPI snapshot refreshed when the
API changes, logs and metrics for new behaviour, and the security checklist reviewed (authorisation and ownership,
input validation, error codes, no secrets in logs).

## Shared conventions

- **One name per concept** in the database, C#, TypeScript, Python, the UI and the docs (`Attempt`, never "session"
  or "try" elsewhere).
- **API:** resource-oriented REST under `/api/v1`, camelCase JSON, ISO-8601 UTC timestamps, enums as PascalCase
  strings. Errors are RFC 9457 problem details with a stable `UPPER_SNAKE` `code`: codes are never renamed, only
  added. Pagination is `page` / `pageSize` → `{items, page, pageSize, totalCount}`. Optimistic concurrency uses
  `rowVersion` and answers `409 CONCURRENCY_CONFLICT`.
- **Wording:** follow [UX_COPY_RULES.md](apec-shield-backend/docs/UX_COPY_RULES.md); CI fails on over-promising
  phrases.

## Backend (.NET)

- .NET 10, nullable enabled, warnings are errors, analyzers (NetAnalyzers, Meziantou, Sonar), `dotnet format`.
- Clean Architecture with feature folders in Application; handlers are plain classes from DI.
- `Result<T>` / `Error` for expected failures; exceptions only for the exceptional.
- Async all the way with `CancellationToken`; EF Core reads use `AsNoTracking` and projections; only parameterised
  `FromSql` / `ExecuteSql` (a test fails on the `*Raw` APIs).
- Central package versions in `Directory.Packages.props`, lock files committed, restore in locked mode. No
  commercially licensed or GPL dependencies (the licence gate fails the build).
- Tests: xUnit v3, Shouldly, NSubstitute, Testcontainers; `Method_State_ExpectedResult`.

## Frontend (TypeScript / React)

- TypeScript `strict`, no `any`. ESLint with zero warnings and Prettier.
- Feature folders under `src/features/`; shared UI in `src/components/`.
- Server state with TanStack Query, forms with React Hook Form + zod.
- Every string goes through i18next; locale parity is tested.
- Accessibility is a requirement: semantic HTML, labels, focus management, AA contrast, reduced motion.
- Web storage only through `src/lib/preferences.ts`; rich text only through the sanitisers in `src/lib/sanitize.ts`.

## AI service (Python)

- Python 3.13 with `uv`, `ruff` (lint + format) and `mypy --strict`.
- Pydantic v2 models at every boundary (`extra="forbid"`); the JSON Schemas in `contracts/` are the API contract.
- Document text and student answers are data, never instructions; no live LLM calls in tests.

## Running the checks locally

```powershell
# backend
dotnet test --solution apec-shield-backend/apec-shield-backend.slnx
# frontend
cd apec-shield-frontend; npm run lint; npm run typecheck; npm test; npm run build; npm run check:build
# AI service
cd apec-shield-ai; uv run ruff check .; uv run mypy; uv run pytest
```
