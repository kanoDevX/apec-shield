# Backend Prompt 09 — Test Suite, Docker, CI/CD & Operations

## Role
Senior .NET DevOps/QA engineer. Attach `PROJECT_SPEC.md` and the full code from prompts 01–08.

## Task

### 1. Tests
- **Unit (xUnit + Shouldly + NSubstitute — avoid FluentAssertions v8+, it has a commercial licence):** domain
  invariants, attempt state machine, grading for all 9 types, violation policy, timing calc,
  pseudonymizer, HMAC signer/validator, sanitizer, CSV-injection escaping.
- **Integration:** `WebApplicationFactory<Program>` + **Testcontainers** (`Testcontainers.MsSql`)
  with a real SQL Server 2022 so RLS and filtered indexes are exercised. `FakeTimeProvider` for
  deadlines/heartbeats. Stub AI service with WireMock.Net.
- **End-to-end exam scenario test:** admin bootstrap → create teacher (MFA via generated TOTP) →
  create group + 30 students → teacher creates module, assigns group, creates test with 10 mixed
  questions, publishes → 30 simulated students start concurrently via HTTP + SignalR clients,
  answer, 3 of them trigger `TabHidden`, 1 stops heartbeats → assert statuses, teacher restores
  one, student resumes and submits → statistics and export are correct.
- **Load sanity:** 300 concurrent attempts with heartbeats every 5 s on one instance — p95 answer
  save < 200 ms on a dev machine (k6 script in `tests/load/`).
- Coverage report (coverlet); target ≥ 80 % for Application and Domain.

### 2. Docker
- `src/backend/ApecShield.Api/Dockerfile`: multi-stage (`mcr.microsoft.com/dotnet/sdk:10.0` →
  `aspnet:10.0` runtime or chiseled image), non-root user, read-only file system except the
  upload volume, `HEALTHCHECK` on `/health/live`.
- `deploy/docker-compose.yml`: `sqlserver` (2022, volume, password from `.env`), `api`,
  `ai-service`, optional `nginx` reverse proxy with TLS. The AI service and SQL Server are on an
  **internal network** with no published ports; only nginx (or api) publishes 443.
  nginx blocks `/api/v1/internal/*` from outside.
- `deploy/.env.example` lists every variable with placeholders and comments; real `.env` is gitignored.

### 3. CI (GitHub Actions, `.github/workflows/backend.yml`)
restore (locked mode) → build (warnings as errors) → unit tests → integration tests
(Testcontainers on ubuntu runner) → `dotnet list package --vulnerable` → gitleaks → publish
Docker image (on `main` only). Cache NuGet.

### 4. Database operations
- Migrations applied by a separate step/job using the `apec_migrator` login
  (`dotnet ef migrations bundle`), never automatically by the running app in production.
- Backup guidance: SQL Server full backup nightly + log backups; restore test monthly.
- Retention: violation events & visits kept 3 years (configurable), AI import files 24 h,
  refresh tokens purged 30 days after expiry.

### 5. Operations docs (`docs/OPERATIONS.md`)
- First run: set env, run migrations, start, open `/setup`, create admin with bootstrap secret,
  remove the secret from env afterwards.
- Key rotation procedure for JWT key (`kid`), HMAC secrets (dual-key window), OpenRouter key.
- What to do during a power outage in an exam (teacher "add time to all" + restore).
- Monitoring: health endpoints, log queries for `TerminatedConnectionLost` spikes (network issue
  in the classroom vs. cheating).

## Acceptance criteria
- `dotnet test` green locally and in CI; E2E scenario passes.
- `docker compose up` brings up a working stack; only the web port is exposed.
- No secrets in the image (`docker history` / layer scan) or repo (gitleaks clean).
