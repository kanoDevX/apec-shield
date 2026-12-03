# AI Prompt 01 — FastAPI Service Setup, HMAC Security, Job Queue & Callbacks

## Role
Senior Python backend engineer (Python 3.12+, async, typing, security). Attach `PROJECT_SPEC.md`
(§2, §7, **§12 contract — implement exactly**, §10 #04 #05 #13 #17 #19 #20).

## Context
The AI service is **internal**: reachable only from the ASP.NET Core API on a private network.
It has **no database access**, no user accounts, and no browser clients.

## Task
Create `apec-shield/src/ai-service/`.

### 1. Stack
- FastAPI + Uvicorn, Pydantic v2 + `pydantic-settings`, `httpx` (async), `structlog`,
  `tenacity` (retries), `orjson`. Package management with **uv** (`pyproject.toml` + `uv.lock`)
  — or pip-tools with pinned hashes if uv is unavailable.
- Layout:
```
src/ai-service/
  pyproject.toml  uv.lock  .env.example  Dockerfile  README.md
  app/
    main.py              (app factory, lifespan, routers)
    config.py            (Settings)
    security/hmac.py     (sign/verify, replay cache)
    api/jobs.py  api/health.py
    jobs/queue.py        (asyncio queue + worker pool, job registry with TTL)
    jobs/callback.py     (signed callback client)
    llm/                 (prompt 02)
    importer/            (prompt 03)
    integrity/           (prompt 04)
    logging.py           (structlog + redaction)
  tests/
```

### 2. Configuration (`Settings`, from env; fail fast on startup if missing/weak)
`OPENROUTER_API_KEY`, `OPENROUTER_BASE_URL=https://openrouter.ai/api/v1`, `OPENROUTER_MODELS`
(comma-separated fallback list), `OPENROUTER_VISION_MODELS`, `OPENROUTER_RPM=15` (stay under 20),
`OPENROUTER_DAILY_BUDGET` (e.g. 950 or 45), `AI_INBOUND_KEY_ID`, `AI_INBOUND_SECRET` (≥ 32 bytes),
`API_CALLBACK_URL` (fixed, e.g. `http://api:8080/api/v1/internal/ai/callbacks`),
`API_CALLBACK_KEY_ID`, `API_CALLBACK_SECRET` (≥ 32 bytes, different from inbound),
`OUTBOUND_ALLOWED_HOSTS=openrouter.ai,api`, `MAX_UPLOAD_MB=10`, `WORKERS=2`, `JOB_TTL_MINUTES=60`.
Secrets typed as `SecretStr`; never printed. `.env.example` with placeholders only.

### 3. Inbound authentication (spec §12.1)
- FastAPI dependency `verify_hmac(request)` on **every** `/v1/*` route: reads raw body bytes,
  checks key id, timestamp window ±300 s, nonce not seen (in-memory TTL cache 10 min; interface
  for Redis), signature `hmac.compare_digest`. Failure → 401 with no detail. `/health` is
  unauthenticated but returns no sensitive info.
- Bind to the internal interface only (`0.0.0.0` inside Docker internal network, never
  published). Disable docs in production (`docs_url=None, redoc_url=None, openapi_url=None`).
- Request size limit middleware (reject > `MAX_UPLOAD_MB` before reading the whole body).

### 4. Job model
- `POST /v1/jobs/{question-import|attempt-analysis|cohort-analysis}` validate payload with
  Pydantic models mirroring §12.4–§12.6 exactly (`extra="forbid"`), register job with the
  **jobId provided by the API** (idempotent: duplicate jobId returns the existing job), enqueue,
  return `202 {jobId}`.
- Worker pool (`WORKERS` asyncio tasks) processes jobs; CPU-heavy parsing runs in a
  `ProcessPoolExecutor` with timeouts (parsing 60 s, whole job 5 min) so a malicious file cannot
  block the event loop.
- `GET /v1/jobs/{jobId}` for polling; results kept `JOB_TTL_MINUTES` in memory then purged
  (the API is the system of record). Uploaded file bytes are kept in memory/temp only during
  processing and **deleted immediately after** (use `tempfile` in a private dir, `try/finally`).
- On completion/failure: send the signed callback (§12.3) with retries (tenacity: 5 tries,
  exponential back-off with jitter). Error codes: `FILE_UNSUPPORTED`, `FILE_TOO_LARGE`,
  `FILE_CORRUPT`, `FILE_PROTECTED`, `NO_QUESTIONS_FOUND`, `LLM_UNAVAILABLE`,
  `LLM_QUOTA_EXCEEDED`, `TIMEOUT`, `INTERNAL`.

### 5. Outbound security (SSRF #05)
- A single `httpx.AsyncClient` factory with an event hook that rejects any request whose host is
  not in `OUTBOUND_ALLOWED_HOSTS`; `follow_redirects=False`; timeouts set. The callback URL comes
  only from config. The service never fetches URLs found in documents.

### 6. Logging (#19)
- structlog JSON; processor that redacts keys matching
  `authorization|api_key|secret|signature|password|text|content|prompt|answer|essay`.
  Never log document content, prompts or model outputs — only sizes, counts, durations, model id,
  job id, error codes.

### 7. Dependencies (#20)
Pinned lockfile, `pip-audit` in CI, Dependabot. Prefer well-maintained libraries.

## Acceptance criteria
- Unsigned or wrongly signed request → 401; replayed nonce → 401; valid → 202.
- Duplicate jobId → same job, no double processing.
- Callback is signed and verifiable by the backend validator (shared test vectors in
  `tests/hmac_vectors.json` — the same vectors are used by the .NET tests).
- Request to a non-allowlisted host raises an error (unit test).
- Logs from a full import job contain no document text (test with captured logs).
