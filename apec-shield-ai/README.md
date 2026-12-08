# APEC Shield — AI service (FastAPI)

Internal service for AI features. **Only the ASP.NET Core API calls it**, over the private Docker network `ai`. It has
no database, no user accounts and no browser clients, and it is never published to the internet. It receives jobs,
processes them in the background and returns results through a signed callback (spec §12).

| Prompt | Contents | Status |
|---|---|---|
| AI 01 | Service, configuration, HMAC signatures, job queue, callbacks, logging | ✅ |
| AI 02 | OpenRouter client (free models, limits, fallback) | — |
| AI 03 | Question import from PDF/DOCX/XLSX/TXT/images | — (TXT intake only) |
| AI 04 | Integrity analysis (attempt, cohort) | — |

## Running

```bash
uv sync                      # .venv from uv.lock (Python 3.13)
uv run pytest                # tests
# local run: variables as in .env.example (ENVIRONMENT=development enables /docs)
uv run uvicorn --factory app.main:create_app --port 8000
```

In production it runs through `deploy/docker-compose.yml`, profile `ai` (`docker compose --profile ai up -d`).
The image runs as a non-root user (uid 10001) and uses only locked dependencies.

## Configuration

All settings come from environment variables; the full list with placeholders is in [`.env.example`](.env.example).
The service **refuses to start** when:

- a secret is missing, shorter than 32 bytes or looks like a placeholder;
- `AI_INBOUND_SECRET` equals `API_CALLBACK_SECRET`;
- the host of `API_CALLBACK_URL` or `OPENROUTER_BASE_URL` is not in `OUTBOUND_ALLOWED_HOSTS`;
- `OPENROUTER_RPM` ≥ 20 (the free-model limit).

Secrets are held as `SecretStr` and never printed.

## API (spec §12.2)

| Method and path | Body | Response |
|---|---|---|
| `POST /v1/jobs/question-import` | multipart: `meta` (JSON) + `file` | `202 {jobId}` |
| `POST /v1/jobs/attempt-analysis` | JSON §12.5 | `202 {jobId}` |
| `POST /v1/jobs/cohort-analysis` | JSON §12.6 | `202 {jobId}` |
| `GET /v1/jobs/{jobId}` | — | `{jobId, type, status, result?, error?, modelUsed?, durationMs?}` |
| `GET /health` | — | `{status, openrouter, queueDepth}` (no signature, no sensitive data) |

- **Signature** on every `/v1/*` request, in the `X-AS-KeyId`, `X-AS-Timestamp`, `X-AS-Nonce` and `X-AS-Signature`
  headers. The signature is `v1=hex(HMAC_SHA256(secret, "{ts}.{nonce}.{METHOD}.{path}.{sha256(body)}"))`, computed
  with the secret's UTF-8 bytes. A request is rejected when its timestamp is more than 300 s off, its nonce was seen
  in the last 10 minutes, or its key id or signature is wrong. Every rejection is a bare `401` with an empty body.
  The shared test vectors in [`tests/hmac_vectors.json`](tests/hmac_vectors.json) are checked both here and by the
  .NET test `HmacVectorTests`.
- **Contract:** Pydantic models with `extra="forbid"` that mirror the .NET records. A `422 INVALID_REQUEST` response
  lists only the field paths, never the submitted values.
- **Idempotency:** the `jobId` comes from the API. Repeating it returns the same job without reprocessing; reusing it
  for a different job type gives `409 JOB_ID_CONFLICT`. A full queue gives `503 QUEUE_FULL` with `Retry-After`.
- **Size limit:** an oversized body gets `413` before it is read (both by `Content-Length` and by the bytes actually
  received).

## Jobs

- `WORKERS` asyncio workers. The whole job has a 5-minute timeout (`TIMEOUT`).
- File parsing runs in a separate process with a 60 s limit, and the process is killed when the limit is exceeded.
  A dedicated process per parse is used instead of `ProcessPoolExecutor`, because a pool cannot stop a task that
  hangs.
- The file is kept only in memory and in a private temporary directory (`0700`), which is deleted in `finally`.
  When the job finishes, its request and file are released.
- Results stay in memory for `JOB_TTL_MINUTES` and are then deleted. The API is the system of record.
- Error codes: `FILE_UNSUPPORTED`, `FILE_TOO_LARGE`, `FILE_CORRUPT`, `FILE_PROTECTED`, `NO_QUESTIONS_FOUND`,
  `LLM_UNAVAILABLE`, `LLM_QUOTA_EXCEEDED`, `TIMEOUT`, `INTERNAL`. Error messages are fixed text and never quote the
  input.
- The file type is detected from its magic bytes and must match the extension.

## Callback (spec §12.3)

The service sends `POST API_CALLBACK_URL` to a URL that comes only from configuration, signed with
`API_CALLBACK_KEY_ID`/`API_CALLBACK_SECRET`. It makes up to 5 attempts with exponential back-off and jitter, and
signs each attempt afresh. If every attempt fails, the result remains available through `GET /v1/jobs/{jobId}`
until the TTL expires.

## Security

- **SSRF:** there is a single `httpx.AsyncClient`. Its hook rejects any host outside `OUTBOUND_ALLOWED_HOSTS`,
  redirects are disabled, and proxy settings are not taken from the environment. The service never opens URLs found
  in documents.
- **Logs:** structlog JSON. The logs contain only ids, types, sizes, counts, durations, models and error codes.
  - Keys like `authorization|api_key|secret|signature|password|text|content|prompt|answer|essay` are redacted at any
    nesting depth.
  - For exceptions, only the type is logged.
  - The access log is turned off.
- **Dependencies:** `uv.lock` is used with `--locked` in CI, plus `pip-audit`, Dependabot (ecosystem `uv`) and a
  CycloneDX SBOM with the licence gate (`compliance.yml`).
