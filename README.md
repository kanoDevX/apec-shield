# APEC Shield

**Online testing platform for APEC Petrotechnic Higher College.** Teachers build tests and exams, students take
them in a monitored browser session, and the college keeps grades, documents and evidence in one place, in
English, Russian and Kazakh.

APEC Shield reduces and records integrity risks; it does not claim to make cheating impossible. Every integrity
signal is shown to a teacher, who makes the decision.

## Highlights

- **Exam engine with server-side control.** Server-owned timers, heartbeats, a single active session per attempt,
  fullscreen enforcement and integrity events (tab switches, focus loss, second tabs, extra displays) reported in
  real time. No special browser is required.
- **Stronger tests by design.** Random draws from a question bank, calculated questions with different numbers for
  every student, per-question time limits, classroom sessions with a rotating PIN, and tests restricted to the
  college network.
- **Teacher tools.** Test builder with autosave, question bank with versioning and QTI / GIFT / Moodle import, live
  monitor, results and statistics, gradebook with weighted items, appeals, essay grading queue, co-teachers.
- **AI assistance for teachers only.** Question import from documents, question generation, translation, quality
  review, integrity summaries and (off by default) essay grading suggestions. Student data is pseudonymised before
  it leaves the API, and AI output is always reviewed by a person.
- **Records.** Official PDF documents (exam record sheets, student result sheets, incident reports) with QR
  verification, semesters and a configurable grading scale.
- **Privacy and compliance.** Versioned privacy policy and terms with re-acceptance, guardian consent for minors,
  data export and erasure requests, retention jobs, a cookie registry and an audit log. Personal data is hosted in
  Kazakhstan under the Law of the Republic of Kazakhstan on personal data and its protection.
- **Accessible.** WCAG 2.2 AA target, keyboard and screen-reader support, reduced motion, high-contrast theme and
  reading settings for exams.

## Architecture

```
            Browser (React SPA)
                    │  HTTPS, cookies + CSRF, SignalR
                    ▼
   nginx (TLS) ──► ASP.NET Core API ──────► SQL Server (row-level security)
                    │      ▲
     HMAC-signed    │      │ signed callback
     jobs (private) ▼      │
               AI service (FastAPI) ──────► OpenRouter (LLM)
```

- The **API** owns all data and every decision. It serves the built SPA, the REST API (`/api/v1`) and the SignalR
  hubs for exams, live monitoring and notifications.
- The **AI service** has no database and no user accounts. It is reachable only from the API on a private network.
- Tokens live only in HttpOnly cookies; access checks happen on the server and again in SQL Server row-level
  security.

## Repository layout

| Path | Contents |
| --- | --- |
| [`apec-shield-backend/`](apec-shield-backend/README.md) | ASP.NET Core 10 API, EF Core, Identity, SignalR, tests |
| [`apec-shield-frontend/`](apec-shield-frontend/README.md) | React 19 + TypeScript + Vite + Tailwind CSS web client |
| [`apec-shield-ai/`](apec-shield-ai/README.md) | Python 3.13 + FastAPI AI service |
| [`deploy/`](deploy) | Docker Compose stack, nginx, SQL Server roles, observability (OpenTelemetry, Prometheus, Grafana, Loki, Tempo) |
| [`tools/`](tools) | Development secrets, licence gate, third-party notices, banned-phrase scan |
| [`.github/`](.github) | CI workflows and Dependabot |

## Getting started (development)

Requirements: .NET SDK 10.0.4xx, Node.js 22+, SQL Server 2022 (Express or LocalDB) and, for AI features,
[uv](https://docs.astral.sh/uv/) with Python 3.13 and an OpenRouter API key.

1. **Secrets.** Generate development secrets for the API (user-secrets) and the AI service (`.env`); nothing is
   written into tracked files:
   ```powershell
   powershell -File tools/dev-secrets.ps1
   ```
2. **API** — migrates the database on start-up in Development:
   ```powershell
   cd apec-shield-backend/src/ApecShield.Api
   dotnet run --launch-profile https      # https://localhost:7266
   ```
   Open the web client at `/setup` once to create the single administrator with the bootstrap secret.
3. **Web client:**
   ```powershell
   cd apec-shield-frontend
   npm ci
   npm run dev                            # http://localhost:5173
   ```
4. **AI service** (optional):
   ```powershell
   cd apec-shield-ai
   uv sync
   uv run uvicorn --factory app.main:create_app --port 8000 --env-file .env
   ```

Each project README has the full configuration reference.

## Deployment

`deploy/docker-compose.yml` runs SQL Server, a one-off migrator, the API (which serves the SPA), the AI service
(profile `ai`) and nginx as the only published port. Copy `deploy/.env.example` to `deploy/.env`, fill in the
secrets, then:

```bash
docker compose -f deploy/docker-compose.yml --profile ai up -d
```

Backups, key rotation, retention, monitoring and exam-day runbooks: [OPERATIONS.md](apec-shield-backend/docs/OPERATIONS.md).

## Quality gates

Every push runs the workflows in `.github/workflows/`:

| Workflow | Checks |
| --- | --- |
| `backend.yml` | Locked restore, build with warnings as errors, unit + integration tests with coverage, vulnerable packages, no source maps in the artifact, container image |
| `frontend.yml` | Type-check, ESLint, Prettier, Vitest, build checks and JS budget, contrast, Playwright with axe |
| `ai.yml` | Ruff, mypy (strict), pytest with coverage, contract schemas, pip-audit, image build and health check |
| `compliance.yml` | SBOMs, licence gate, third-party notices, banned-phrase scan |

Secrets are scanned with gitleaks in CI and in the pre-commit hook.

## Documentation

- [Security controls](apec-shield-backend/docs/SECURITY.md) and [database security](apec-shield-backend/docs/database-security.md)
- [Compliance](apec-shield-backend/docs/COMPLIANCE.md), [data inventory](apec-shield-backend/docs/DATA_INVENTORY.md),
  [sub-processors](apec-shield-backend/docs/SUBPROCESSORS.md)
- [Operations](apec-shield-backend/docs/OPERATIONS.md)
- [Integrity model](apec-shield-ai/docs/INTEGRITY_MODEL.md)
- [Accessibility](apec-shield-frontend/docs/ACCESSIBILITY.md) and [UX copy rules](apec-shield-backend/docs/UX_COPY_RULES.md)
- [Contributing](CONTRIBUTING.md)
