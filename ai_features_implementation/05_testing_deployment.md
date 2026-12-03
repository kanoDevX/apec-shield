# AI Prompt 05 — Tests, Quality Gates, Docker & CI for the AI Service

## Role
Python QA/DevOps engineer. Attach `PROJECT_SPEC.md` (§10, §12) and the full AI service code.

## Task

### 1. Tests (`pytest`, `pytest-asyncio`, `respx` for httpx mocking, `hypothesis` for parsers)
- HMAC: shared vectors `tests/hmac_vectors.json` (identical file used by the .NET tests) for sign
  & verify; timestamp window; replay.
- Contract tests: JSON Schemas exported from the Pydantic models (`scripts/export_schemas.py`
  → `contracts/*.schema.json`) — the backend CI validates its DTO serialisation against the same
  files, so both sides stay in sync with spec §12.
- Importer: golden-file tests for all fixtures (prompt 03); fuzzing of DOCX/PDF/CSV parsers with
  `hypothesis` / malformed files — must never crash the worker, only return error codes.
- Integrity: signal unit tests, calibration regression (FPR thresholds), collusion tests.
- OpenRouter client: fallback, repair retry, rate limiter, quota exhaustion, 429 with Retry-After.
- Security: unsigned requests, oversized body, non-allowlisted outbound host, log redaction.
- Coverage ≥ 85 % (`pytest-cov`), `mypy --strict`, `ruff` (lint + format).

### 2. Docker
- Multi-stage `Dockerfile` on `python:3.12-slim`: install with uv from the lockfile, copy app,
  run as non-root user, read-only root FS (writable `/tmp` tmpfs), `HEALTHCHECK` on `/health`,
  `uvicorn app.main:app --host 0.0.0.0 --port 8000 --workers 1 --proxy-headers=false`.
- No secrets in the image; all via env. `.dockerignore` excludes tests/fixtures/.env.
- In `deploy/docker-compose.yml` (shared with backend prompt 09) the service is on the internal
  network only, **no `ports:` published**, egress allowed to `openrouter.ai` and `api`.

### 3. CI (`.github/workflows/ai-service.yml`)
`uv sync --frozen` → ruff → mypy → pytest (no live LLM) → `pip-audit` → gitleaks → build image.
Optional manual workflow `live-smoke` running `pytest -m live` with the OpenRouter key from
GitHub secrets (never printed).

### 4. Docs (`src/ai-service/README.md`)
- How to get an OpenRouter key, recommended one-time $10 top-up for 1000 free requests/day,
  how to run `scripts/list_free_models.py` and set `OPENROUTER_MODELS`.
- Privacy statement: what data is sent to OpenRouter (pseudonymised timing signals, document
  text of teacher uploads) and what is never sent (student names, logins, IPs, essays).
- Runbook: quota exhausted, model removed from the free list, OpenRouter outage (import paused,
  integrity uses template summaries).

## Acceptance criteria
- CI green; image runs as non-root; `/health` OK.
- Contract schemas match the backend DTOs (cross-check job in backend CI).
- `pip-audit` clean.
