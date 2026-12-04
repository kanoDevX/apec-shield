# APEC Shield — Backend (ASP.NET Core 10)

Clean Architecture solution for the APEC Shield exam platform API.

```
src/
  ApecShield.Domain          entities, value objects, domain rules (no dependencies)
  ApecShield.Application     use cases, DTOs, validators, ports
  ApecShield.Infrastructure  EF Core / SQL Server, Identity, storage, external clients
  ApecShield.Api             HTTP endpoints, SignalR hubs, middleware, composition root
tests/
  ApecShield.UnitTests       domain, application and architecture tests
  ApecShield.IntegrationTests  in-memory API host (WebApplicationFactory) + SQL Server
```

## Prerequisites
- .NET SDK 10.0.4xx (`global.json`)
- SQL Server 2022+ — for development the bundled **LocalDB** `(localdb)\MSSQLLocalDB` is used
  (see `appsettings.Development.json`).

## First run (development)
```powershell
cd apec-shield-backend/src/ApecShield.Api
# 32 random bytes, base64 — stored in your user profile, never in the repository
dotnet user-secrets set "Jwt:SigningKey" "<base64-32-bytes>"
dotnet user-secrets set "Security:IpHashKey" "<base64-32-bytes>"
# one-time secret for creating the single Admin at /setup (at least 32 characters)
dotnet user-secrets set "Bootstrap:AdminSecret" "<random-32+-chars>"
# AI gateway: three different random values of at least 32 bytes (e.g. `openssl rand -hex 32`);
# the AI service must be configured with the same inbound/callback secrets
dotnet user-secrets set "AiService:InboundSecret" "<random-hex-64>"
dotnet user-secrets set "AiService:CallbackSecret" "<random-hex-64>"
dotnet user-secrets set "AiService:PseudonymPepper" "<random-hex-64>"
dotnet run --launch-profile https
```
- API: `https://localhost:7266` (http `5204`) · health: `/health/live`
- API reference (Development only): `/scalar` · OpenAPI document: `/openapi/v1.json`

The app **refuses to start** when a required secret or the connection string is missing.

In Development the database is migrated on start-up (`Seed:MigrateOnStartup`). To create demo
accounts set `Seed:DemoData` to `true` (e.g. `dotnet user-secrets set "Seed:DemoData" "true"`):
two teachers, five students, a group and a module are created, and their **random** passwords are
printed once to the console. No user is ever seeded with a fixed password; the single Admin is
created by the bootstrap flow (backend prompt 03).

## Authentication (summary)
- Access JWT (10 min) and rotating refresh token live only in HttpOnly, Secure, SameSite=Strict
  cookies (`as_access`, `as_refresh` on `/api/v1/auth`); no token is ever in a response body.
- CSRF: call `GET /api/v1/auth/csrf` once, then send the `XSRF-TOKEN` cookie value in the
  `X-XSRF-TOKEN` header on every POST/PUT/PATCH/DELETE.
- MFA (TOTP) is mandatory for Admin and Teacher; until enrolled they get a limited session that
  can only enroll. Temporary passwords give a limited session that can only change the password.
- First start: `GET /api/v1/setup/status` → `POST /api/v1/setup/admin` with the bootstrap secret.
  After that the endpoint is 404 forever; a filtered unique index allows only one Admin.

## Exam engine (summary)
- The server is the only authority for time, state and violations. Student API: `/api/v1/me/*`;
  exam session cookie `as_exam` (HttpOnly, `Path=/`) is required by every exam call and by the hub.
- Questions are served one at a time with per-attempt opaque option ids; keys never leave the server.
- Time per question = sum of server-side visits; every exam response carries `X-Server-Time`.
- SignalR hub `/hubs/exam`: one connection per attempt (a second tab = `MultipleSessions`), heartbeats
  every 5 s cross-checked against reported events.
- Background sweep (every `Exam:SweepIntervalSeconds`): auto-submit after deadline + 5 s grace,
  `TerminatedConnectionLost` after the test's heartbeat timeout. Safe with several instances
  (row lock per attempt).

## Teacher results and live controls (summary)

- `GET /tests/{id}/attempts` — one row per assigned student (latest counted attempt, risk, verdict); filter by
  `status` / `risk` / `flagged` / `search`, sort by `name|score|startedAt|duration|violations|risk`, paged.
- `GET /attempts/{id}` — answers with keys, visit timeline, violations, restores, integrity report (UA and IP hash only).
- `POST /attempts/{id}/grade`, `POST /tests/{id}/regrade` (teacher points survive a regrade),
  `PUT /attempts/{id}/integrity-verdict`.
- `POST /attempts/{id}/restore` — `ResumeSameAttempt` (terminated only; time left + extra, at least 60 s, window
  ignored) or `GrantNewAttempt` (also after a timeout; the attempt is voided and a personal override extends the
  window by `Exam:GrantedAttemptWindowHours`). More than 3 restores for a student are flagged.
- `POST /attempts/{id}/force-end`, `POST /attempts/{id}/add-time`, `POST /tests/{id}/add-time-all`.
- `/hubs/monitor` (`JoinTest(testId)` after an ownership check) pushes `AttemptChanged`, `Progress` (≤ 1 per 5 s),
  `Violation`, `AttemptEnded`, `HeartbeatState`; `GET /tests/{id}/live` is the snapshot.
- `GET /tests/{id}/statistics`, `GET /modules/{id}/statistics` — histogram, mean/median/σ, pass rate, item analysis
  (p, upper/lower 27 % D, point-biserial, distractors) with review flags.
- `GET /tests/{id}/export?format=xlsx|csv&lang=en|ru|kk` — every text cell is neutralised against formula injection.
- Students: `GET /me/attempts/{id}/result` honours `ResultVisibility`; answers are revealed only when the test is
  closed or past every window and no attempt is still active.

## AI gateway (summary)

The browser never talks to the AI service; the API queues jobs and calls it in the background.

- `POST /ai/import` (multipart `file`, `testId`, `suggestAnswers`, `defaultPoints`) → `202 {jobId}` for a draft test
  without attempts. Files ≤ 10 MB: `.pdf .docx .txt .xlsx .csv .png .jpg .jpeg`, verified by content (PDF/PNG/JPEG
  magic, strict UTF-8/UTF-16 text, OOXML `[Content_Types].xml` main part). Packages with > 1000 entries, an entry
  > 50 MB, > 100 MB in total, compression ratio > 100 or macros are rejected. Import files are deleted after 24 h.
- `GET /ai/jobs/{id}` — owner only; the import draft (spec §12.4) is returned, never inserted automatically
  (the builder calls `POST /tests/{id}/questions/bulk` after review). `POST /ai/analysis/attempts/{id}`,
  `POST /ai/analysis/tests/{id}` re-run analyses; `GET /integrity-reports?testId=`, `GET /integrity-reports/{id}`.
- Limits: rate policy `ai` (10/min per teacher) and `AiService:DailyQuotaPerTeacher` (100) per college day →
  `429 AI_QUOTA_EXCEEDED` with `Retry-After` and `resetsAt`. Automatic analyses do not count.
- Automatic analysis: an attempt is analysed once its test has `AttemptAnalysisMinimumCohort` (5) finished attempts
  or is over; a test that is over gets one cohort (collusion) analysis. One pending job per (type, target).
- Requests are pseudonymized (`a_/t_/q_` + 16 hex of `HMAC_SHA256(PSEUDONYM_PEPPER, kind:guid)`; mapping stored in
  the job). No names, logins, IPs or answer text leave the API — only essays in cohort requests, compared locally by
  the AI service.
- Outgoing calls: `AiService:BaseUrl` must be on `AiService:AllowedHosts` (checked at start-up), no redirects,
  HMAC-signed (`X-AS-KeyId/Timestamp/Nonce/Signature`, spec §12.1), retry with jitter + circuit breaker. If the AI
  service is down the job stays `Queued` and is retried 5 times with exponential back-off, then fails with
  `AI_SERVICE_UNAVAILABLE`. Jobs without a callback are polled after 5 min and fail with `AI_JOB_TIMEOUT` after 60.
- Callback `POST /api/v1/internal/ai/callbacks`: HMAC with `API_CALLBACK_SECRET` (±300 s, nonce replay cache 10 min,
  constant-time compare), ≤ 2 MB, optional `AiService:CallbackAllowedNetworks` (CIDR). Exempt from CSRF (no browser
  can produce the signature). **The reverse proxy must not route `/api/v1/internal/*` from the internet.**
  Idempotent; results are validated against typed contracts (`AI_RESULT_INVALID` otherwise), summaries are reduced
  to plain text (≤ 2000 chars), and the teacher gets `AiJobCompleted {jobId}` on `/hubs/monitor`.
- Secrets: `AI_INBOUND_SECRET`, `API_CALLBACK_SECRET`, `PSEUDONYM_PEPPER` (environment variables, or the
  `AiService:*` settings) — at least 32 bytes, the two signing secrets different. The OpenRouter key lives only in the
  AI service.

## Question bank (summary, BE10)

- Categories: a tree of at most 6 levels per teacher (`/bank/categories`, move with cycle/depth checks, delete only when
  empty). Sharing a category (and its subtree) with another teacher as **Viewer** (read, add to own tests, draw rules)
  or **Editor** (also add/edit questions); without a share every bank id answers 404.
- Questions: every save of changed content is a new immutable version (`/bank/questions/{id}/versions`, `/diff`);
  tests hold copies, and an attempt records the version it was served, so later edits never change a review or a
  grade. `update-from-bank` refreshes a draft test's copy. Tags (≤ 10, normalised), search with filters (`LIKE`, not
  full text), bulk move/tag/archive (all or nothing), usage per version (served count, p-value) in the caller's tests.
- Draw rules (`/tests/{id}/draw-rules`): "N questions from a category" with optional subcategories, difficulty, tags
  (all must match) and points. Publishing checks each pool (`DRAW_POOL_TOO_SMALL` with available/required,
  overlapping pools by Hall's condition, warning below 2×N) and **freezes** the pools (max 2000 questions each) into
  hidden copies. Each attempt draws with a cryptographic RNG, without replacement across rules and fixed questions;
  `BalanceDifficulty` keeps the easy/medium/hard mix of the pool.
- Import/export (`/bank/import/preview`, `/bank/import`, `/bank/categories/{id}/export`; `format` = `ApecJson`,
  `MoodleXml`, `Gift`, `Aiken` (import only), `Qti21`): preview report per item (`Ok`, `ConvertedWithLoss` with loss
  codes, `Unsupported` with the reason), then the confirmed import in one transaction, optionally creating the
  file's categories as subcategories. Calculated Moodle questions are converted since BE11 (below). APEC JSON is lossless; GIFT round-trips losslessly for what GIFT can
  express (ordering and multi-blank questions are skipped on export; metadata in `// [tag:…] [points:…]` comments).

## Calculated questions and per-question time (summary, BE11)

- Type `Calculated`: up to 8 variables (`min`/`max`/`step`/`decimals`), a formula, a tolerance (`Absolute` or
  `Relative` ≤ 1), answer decimals and an optional unit. The question text uses `{name}` placeholders.
- The formula is parsed by our own recursive-descent evaluator (`Domain/Questions/Calculated/Formula`): ASCII only,
  `+ - * / ^`, parentheses, `pi`, `e` and a fixed list of functions (`sqrt abs ln log10 exp sin cos tan asin acos
  atan min max pow round`). Limits: 500 characters, depth 32, 200 nodes. Nothing is compiled or reflected, so
  `System.IO.File.Delete(x)` or `while(x){}` are just syntax errors with a position.
- Each attempt draws its own values with a CSPRNG at start; the values and the expected result are stored on the
  attempt question, and grading compares against them (within tolerance, or equal to the value rounded to the answer
  decimals). `sharedVariableGroup` reuses values between questions of the same attempt. Students type the number
  with `,` or `.`; the student payload has only the substituted text and the unit — never the formula, ranges,
  tolerance or expected value. The student review shows the correct value, the teacher review also the variables.
- `POST /api/v1/questions/calculated/preview` returns 1–20 samples (values, expected, substituted text). Publishing
  (and bank save / import) samples 1000 times and refuses `FORMULA_UNSTABLE` if NaN/∞ or division by zero is
  possible.
- Moodle XML `calculated`/`calculatedsimple` are imported and exported (wildcards ↔ variables; `calculatedmulti` and
  `{=…}` text formulas are reported as unsupported). GIFT and QTI skip calculated questions on export.
- Per-question time limit (`timeLimitSeconds`, 10–3600, any question type) only in **linear** tests. The clock starts
  when the question is first served (`questionDeadlineAt` in the payload); after it (+2 s grace) answers are refused
  with `QUESTION_TIME_EXPIRED`, the student may move on, and the hub sends `QuestionExpired`. The AI analysis
  receives `timeLimitMs`.
- New codes: `FORMULA_EMPTY`, `FORMULA_TOO_LONG`, `FORMULA_INVALID`, `FORMULA_INVALID_CHARACTER`,
  `FORMULA_INVALID_NUMBER`, `FORMULA_UNBALANCED_PARENTHESES`, `UNKNOWN_VARIABLE`, `UNKNOWN_FUNCTION`,
  `FORMULA_ARGUMENT_COUNT`, `FORMULA_TOO_DEEP`, `FORMULA_TOO_COMPLEX` (field errors carry `position`),
  `FORMULA_UNSTABLE`, `CALC_VARIABLES_COUNT`, `CALC_VARIABLE_INVALID`, `CALC_VARIABLE_DUPLICATE`,
  `CALC_VARIABLE_NAME_INVALID`, `CALC_VARIABLE_RANGE_INVALID`, `CALC_VARIABLE_DECIMALS_INVALID`,
  `CALC_TOLERANCE_INVALID`, `CALC_ANSWER_DECIMALS_INVALID`, `CALC_UNIT_INVALID`, `CALC_GROUP_INVALID`,
  `ANSWER_NUMBER_INVALID`, `QUESTION_TIME_LIMIT_INVALID`, `TIME_LIMIT_REQUIRES_LINEAR`, `QUESTION_TIME_EXPIRED`;
  import: `CALCULATED_MULTI_NOT_SUPPORTED`, `CALCULATED_TEXT_FORMULA_NOT_SUPPORTED`, `SHARED_DATASET_AS_PRIVATE`,
  `SIGNIFICANT_FIGURES_AS_DECIMALS`, `GEOMETRIC_TOLERANCE_AS_RELATIVE`, `DISTRIBUTION_SIMPLIFIED`,
  `DECIMALS_LIMITED`.

## Classroom sessions, networks, accommodations and test kinds (summary, BE12)

- **Test kinds (F10)** — `kind`: `Exam` | `Quiz` | `Practice`; `GET /api/v1/tests/kind-presets` gives the starting
  values (a missing `antiCheat` block takes the kind's preset). Exam: full lockdown, terminate at once, results after
  the test closes. Quiz: warn then terminate (2 warnings), review right after submitting. Practice: no lockdown, **no
  violations recorded**, unlimited attempts, every answer is final and comes back with instant feedback (correct
  option ids in the attempt's opaque ids, accepted answers, the explanation); practice attempts are `isPractice`,
  left out of statistics (`?includePractice=true` to include them), out of the module gradebook and out of AI
  analysis. Practice tests cannot use sessions or networks. The kind is locked once students took the test.
- **Networks (F08)** — Admin: `GET/POST /api/v1/admin/networks`, `PUT/DELETE /api/v1/admin/networks/{id}` (name +
  1–20 canonical CIDRs, IPv4/IPv6; host bits set or `/0` refused). Teachers list them (`GET /api/v1/networks`) and
  restrict a test with `allowedNetworkIds` (≤ 10). Start, resume and **every** exam request check the client address;
  leaving the networks during a running attempt is the violation `NetworkNotAllowed`. The address is the TCP peer,
  or `X-Forwarded-For` only from `ForwardedHeaders:KnownProxies` (one hop).
- **Eligibility** — `GET /api/v1/me/tests/{id}/eligibility`: `eligible`, the failing codes, kind, whether an access
  code / session is needed, the student's own window, duration and attempts left.
- **Classroom sessions (F07)** — teacher: `POST /api/v1/tests/{id}/sessions {room, lateJoinCutoffMinutes 0–60,
  requireSession, lateJoinTimeMode FromSessionStart|FromOwnStart}`, `GET …/sessions[/{sessionId}]`,
  `GET …/{sessionId}/pin` (6 digits, changes every 30 s), `POST …/{sessionId}/start|pause|resume|close`,
  `DELETE …/{sessionId}/participants/{studentId}` (lobby only). Student: `POST /api/v1/me/sessions/join {pin}`
  (current or previous step; 5 tries/min, 5-minute lock after 10 failures), `GET /api/v1/me/sessions/{id}`, hub
  `/hubs/lobby` (`JoinSession(id)` → `SessionChanged`, `Kicked`). "Start for everyone" creates every lobby attempt in
  one transaction with the same start time; the student's start call then receives its session token. Pause freezes
  the timers, hides questions (`ATTEMPT_PAUSED`) and counts no violations; the exam hub sends `SessionPaused`. Late
  joiners are accepted until the cutoff. The monitor hub sends `LobbyChanged`.
- **Accommodations and overrides (F09)** — Admin: `GET /api/v1/admin/accommodations`,
  `PUT/DELETE /api/v1/admin/students/{id}/accommodation {timeMultiplier 1.0–3.0, extraMinutes 0–240, note}` (the note
  is private and never logged). Teacher: `GET/POST /api/v1/tests/{id}/overrides`, `PUT/DELETE …/overrides/{id}`
  (student **or** group, window / duration / extra attempts, reason required) and `GET /api/v1/tests/{id}/terms`.
  Precedence per field: student override > group override > test; duration = `round(base × multiplier + extra)`,
  at most 600; accommodations apply to Exam and Quiz. Results and exports show the adjustment ("+50 % time").
- New codes: `NETWORK_NOT_ALLOWED`, `NETWORK_CIDR_INVALID`, `NETWORK_CIDR_TOO_WIDE`, `NETWORK_CIDRS_COUNT`,
  `NETWORK_NAME_INVALID`, `NETWORK_NAME_TAKEN`, `NETWORK_NOT_FOUND`, `NETWORK_IN_USE`, `TEST_NETWORKS_INVALID`,
  `PRACTICE_RESTRICTIONS_NOT_ALLOWED`, `PRACTICE_ANSWER_FINAL`, `ATTEMPT_PAUSED`, `SESSION_NOT_FOUND`,
  `SESSION_PIN_INVALID`, `SESSION_PIN_TOO_MANY_ATTEMPTS`, `SESSION_JOIN_CLOSED`, `SESSION_KICKED`, `SESSION_REQUIRED`,
  `SESSION_NOT_STARTED`, `SESSION_PAUSED`, `SESSION_NOT_FOR_PRACTICE`, `SESSION_TEST_NOT_PUBLISHED`,
  `SESSION_INVALID_TRANSITION`, `SESSION_PARTICIPANT_STARTED`, `SESSION_ROOM_INVALID`,
  `SESSION_LATE_JOIN_CUTOFF_INVALID`, `ACCOMMODATION_MULTIPLIER_INVALID`, `ACCOMMODATION_EXTRA_MINUTES_INVALID`,
  `ACCOMMODATION_EMPTY`, `ACCOMMODATION_NOTE_INVALID`, `ACCOMMODATION_NOT_FOUND`, `STUDENT_NOT_FOUND`,
  `OVERRIDE_TARGET_INVALID`, `OVERRIDE_WINDOW_INVALID`, `OVERRIDE_DURATION_INVALID`, `OVERRIDE_EXTRA_ATTEMPTS_INVALID`,
  `OVERRIDE_EMPTY`, `OVERRIDE_REASON_REQUIRED`, `OVERRIDE_NOT_FOUND`, `OVERRIDE_EXISTS`,
  `OVERRIDE_STUDENT_NOT_ASSIGNED`, `OVERRIDE_GROUP_NOT_FOUND`.

## Security (summary)
The 20 controls of spec §10, where each is implemented and which tests prove it: [docs/SECURITY.md](docs/SECURITY.md).
Production start-up refuses to run without: real host names in `AllowedHosts` (not `*`), `DataProtection:KeysPath`
(persistent key ring) and, on non-Windows hosts, `DataProtection:CertificatePath` (+ `CertificatePassword` from the
secret store) to encrypt the keys at rest. CORS exists only in Development (`Cors:DevOrigins`, default
`https://localhost:5173`). CI (`/.github/workflows/backend.yml`) restores in locked mode, fails on vulnerable
packages, runs all tests, checks the publish output for source maps/PDBs and scans for secrets with gitleaks.

## Tests
```powershell
dotnet test --solution apec-shield-backend.slnx
```
Tests run on Microsoft.Testing.Platform (xUnit v3, Shouldly, NSubstitute). Integration tests create a throw-away
database per test class and drop it afterwards, on the first of:
- a **Testcontainers** SQL Server 2022 container when `APECSHIELD_TEST_CONTAINERS=1` (CI; needs Docker),
- the server in `APECSHIELD_TEST_SQL`,
- LocalDB.

- `Scenario/ExamScenarioTests` is the end-to-end exam day: admin bootstrap → teacher with temporary password and
  TOTP → group of 30 students → module and a 10-question test of 8 types → 30 concurrent students over HTTP + SignalR
  (3 switch the tab, 1 loses the connection) → restore and resume → statistics and export.
- Coverage (coverlet, target ≥ 80 % for Application and Domain, enforced in CI on unit + integration merged):
  ```powershell
  dotnet test --solution apec-shield-backend.slnx -- --coverlet --coverlet-output-format cobertura --results-directory ./TestResults/coverage
  py tests/coverage/check_coverage.py --min 80 --assembly ApecShield.Application --assembly ApecShield.Domain "TestResults/coverage/*.xml"
  ```
- Load sanity (k6, 300 attempts, p95 answer save < 200 ms): [tests/load/README.md](tests/load/README.md).

## Deployment
Docker image `src/ApecShield.Api/Dockerfile` (chiseled, non-root, read-only root file system, `HEALTHCHECK` via
`--health-check`) and the compose stack `../deploy/docker-compose.yml` (nginx with TLS as the only published port;
SQL Server and the AI service on internal networks; migrations as a separate `migrator` job with `apec_migrator`).
First run, backups, retention, key rotation, exam outages and monitoring: [docs/OPERATIONS.md](docs/OPERATIONS.md).

## Conventions
See `../ENGINEERING_STANDARDS.md`. Highlights: warnings are errors, analyzers (NetAnalyzers,
Meziantou, Sonar), central package versions in `Directory.Packages.props`, lock files committed,
one type per file, `Result<T>` for expected failures, stable error codes in problem details.

## Database
```powershell
dotnet ef migrations add <Name> --project src/ApecShield.Infrastructure --startup-project src/ApecShield.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/ApecShield.Infrastructure --startup-project src/ApecShield.Api
```
- Row-level security, session context and least-privilege logins: [docs/database-security.md](docs/database-security.md).
- Production setup: `../deploy/sql/01_logins_and_roles.sql` → migrations as `apec_migrator` →
  `../deploy/sql/02_post_migration_permissions.sql`. The API connects as `apec_app` (never `db_owner`).
- Only `FromSql` / `SqlQuery` / `ExecuteSql` with interpolated parameters; `*Raw` APIs fail a test.
