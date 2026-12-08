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

## LLM client (OpenRouter, AI prompt 02)

Code: `app/llm/`. Handlers use the `LlmClient` interface (`complete_json(task, messages, schema, ...)`); tests use
`FakeLlmClient`.

- **Models are configuration, not code.** `OPENROUTER_MODELS` is the fallback order for text,
  `OPENROUTER_VISION_MODELS` the order for scanned pages. Model metadata (`GET /api/v1/models`) is loaded at start-up
  and refreshed every `OPENROUTER_MODELS_REFRESH_HOURS`; a configured model that disappeared is skipped and logged as
  `MODEL_UNAVAILABLE`. `:online` variants (web search) are never used.
- **Choosing models:** run `uv run python scripts/list_free_models.py`. It lists the free models (price 0 or `:free`)
  with context length, output mode and vision support, and prints suggested `OPENROUTER_MODELS=` /
  `OPENROUTER_VISION_MODELS=` lines. Prefer large instruction-tuned models with ≥ 32k context and structured-output
  support, and check a few real imports in Russian and Kazakh before switching.
- **Output:** models with `structured_outputs` get `response_format: json_schema` with `strict: true` and
  `provider.require_parameters: true`; models with only `response_format` get JSON mode plus the schema in the system
  prompt; others get the schema in the prompt only. Every answer is validated with Pydantic (```` ```json ```` fences
  are tolerated, nothing is ever `eval`-ed).
- **Fallback:** per model up to 3 tries on 429 / 5xx / timeout (exponential back-off with jitter, `Retry-After`
  honoured, at most 60 s). Invalid output → one repair retry on the same model with the validation errors → next
  model. Other 4xx → next model. 401/403 → `LLM_UNAVAILABLE` at once. OpenRouter's daily free-model limit or 402 →
  `LLM_QUOTA_EXCEEDED` until 00:00 UTC.
- **Limits:** one sliding-window limiter for the whole process (`OPENROUTER_RPM` per 60 s, below the free limit of
  20/min). Teacher-facing jobs (import) go before background jobs (analysis). `OPENROUTER_DAILY_BUDGET` counts every
  HTTP request and resets at 00:00 UTC.
- **`/health`** adds `openrouter` (`ok`/`degraded`), `requestsToday`, `budget` and `degraded`. Degraded means the
  budget is used up, no configured model exists, or the last 5 calls all failed.
- **Prompt injection:** document text is DATA. The system message says so (`DATA_GUARD`), the text is wrapped in
  `<document>…</document>` and look-alike delimiters inside are neutralised. No tools, functions or plugins are sent;
  temperature is 0.1.
- **Privacy:** free endpoints may log prompts. The API sends pseudonymised data only and never essays.
  `OPENROUTER_DATA_COLLECTION=deny` limits routing to providers that do not store data.
- **Live smoke test:** `OPENROUTER_API_KEY=... uv run pytest -m live` sends one synthetic question. It is skipped by
  default and in CI.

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
