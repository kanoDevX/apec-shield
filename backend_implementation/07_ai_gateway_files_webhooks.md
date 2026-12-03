# Backend Prompt 07 — AI Gateway: Jobs, File Hand-off, HMAC Signatures & Callbacks

## Role
Senior .NET integration engineer. Attach `PROJECT_SPEC.md` (§7, **§12 contract — follow exactly**,
§10 #04 #05 #13 #17 #19) and code from prompts 01–06.

## Task
Connect the API to the Python AI service. The browser only ever talks to the API.

### 1. Teacher AI endpoints (`/api/v1/ai`, Teacher + MFA, rate limit `ai`: 10/min, daily quota per teacher, default 100 → 429 `AI_QUOTA_EXCEEDED` with reset time)
- `POST /ai/import` (multipart: `file`, `testId`, `suggestAnswers`, `defaultPoints`)
  1. Teacher must own the test and the test must be editable (Draft, no attempts).
  2. File rules: ≤ 10 MB; allowed `.pdf .docx .txt .xlsx .csv .png .jpg .jpeg`; verify magic bytes
     (PDF `%PDF-`, DOCX/XLSX = ZIP `PK\x03\x04` **plus** `[Content_Types].xml` with the expected
     main part, PNG/JPEG signatures, TXT/CSV must be valid UTF-8/UTF-16 without NUL bytes).
     ZIP-based files: reject if > 1000 entries, any entry > 50 MB uncompressed, total
     uncompressed > 100 MB, compression ratio > 100, or macro parts (`vbaProject.bin`).
  3. Store as `StoredFile(Purpose=AiImport)`; create `AiJob(Queued)`; send to the AI service via
     a background queue (`Channel<T>`-based `AiDispatchQueue` + hosted service), not inside the
     HTTP request. Return `202 {jobId}`.
  4. AI import files are deleted after 24 h by a cleanup job.
- `GET /ai/jobs/{id}` → status/result (owner only). For QuestionImport the result is the draft
  from §12.4 — **not** inserted automatically. The frontend calls
  `POST /tests/{testId}/questions/bulk` (prompt 04) after teacher review.
- `POST /ai/analysis/attempts/{attemptId}` (manual re-run) and
  `POST /ai/analysis/tests/{testId}` (cohort) — owner only.
- `GET /integrity-reports?testId=` / `GET /integrity-reports/{id}`.

### 2. Automatic analysis triggers
- When an attempt reaches any final state (Submitted, AutoSubmitted, Terminated*), enqueue an
  `AttemptAnalysis` job — but only once the test has ≥ 5 finished attempts (cohort baseline);
  before that, queue them and run when the threshold is reached or the test closes.
- When a test closes → enqueue `CohortAnalysis`.
- Deduplicate: one pending job per (type, attemptId/testId).

### 3. Pseudonymisation (spec §12.7)
- `IPseudonymizer` with `PSEUDONYM_PEPPER` (secret, ≥ 32 bytes). Build request DTOs that contain
  **only** refs and numeric/timing data. Unit test: serialise a request and assert it contains no
  GUIDs from the DB, no FullName, UserName, email, IP or free text (except essays in cohort
  requests, which the AI service keeps local).
- Offsets are milliseconds relative to attempt start (attempt analysis) or a test epoch (cohort).

### 4. Outgoing HTTP client (`IAiServiceClient`)
- Typed `HttpClient` with `BaseAddress` from config **validated at startup** (must be `http(s)`,
  host in allowlist `AiService:AllowedHosts`); `AllowAutoRedirect = false`; timeout 30 s for job
  submission. No user input ever influences the URL (**SSRF**).
- `HmacSigningHandler : DelegatingHandler` implements the §12.1 signature over the exact bytes sent
  (buffer multipart content before signing).
- Resilience: `Microsoft.Extensions.Http.Resilience` standard pipeline (retry with jitter on
  5xx/408/429 respecting `Retry-After`, circuit breaker). If the AI service is down → job stays
  `Queued` and is retried (max 5 times, exponential back-off), then `Failed` with
  `AI_SERVICE_UNAVAILABLE`.

### 5. Incoming callback `POST /api/v1/internal/ai/callbacks` (webhook #17)
- Not under any user auth; protected by `HmacValidationFilter` (§12.1 rules, `API_CALLBACK_SECRET`,
  nonce replay cache in `IMemoryCache` with 10 min TTL, constant-time compare with
  `CryptographicOperations.FixedTimeEquals`). Exempt from antiforgery (documented). Reject
  bodies > 2 MB.
- Optional network restriction: only accept from configured internal CIDR (`AiService:CallbackAllowedNetworks`).
  In production the reverse proxy must **not** route `/api/v1/internal/*` from the internet.
- Idempotent: if the job is already `Completed`, return 200 without changes.
- Validate the result JSON against strongly typed DTOs; on failure mark job `Failed`
  (`AI_RESULT_INVALID`). Map refs back to ids; store `IntegrityReport` rows; sanitise any text
  (`summary`) with HtmlSanitizer (plain text only, max 2000 chars) before saving.
- After saving: notify the teacher through `/hubs/monitor` (`AiJobCompleted {jobId}`).

### 6. Secrets (#13)
- `AI_INBOUND_SECRET`, `API_CALLBACK_SECRET`, `PSEUDONYM_PEPPER` from env/secret store; startup
  validation of length; never logged. The OpenRouter key lives **only** in the AI service — the
  API must not have it.

## Acceptance criteria
- Uploading a valid DOCX returns 202 and later the job shows `Completed` with a draft (use a
  WireMock/stub AI service in integration tests).
- Callback with wrong signature, stale timestamp, or replayed nonce → 401; valid → 200;
  same valid callback twice → no duplicate reports.
- Zip bomb DOCX and macro-enabled XLSX are rejected.
- Serialised analysis request contains no personal data (unit test).
- Teacher B cannot read Teacher A's jobs or reports (404).
