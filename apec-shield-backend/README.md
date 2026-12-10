# APEC Shield — Backend API

ASP.NET Core 10 API of APEC Shield, the college's online testing platform. It owns all data and every decision:
authentication, modules and tests, the exam engine with server-side timing and integrity rules, results and the
gradebook, official PDF documents, notifications, settings, privacy and legal compliance, and the gateway to the
internal AI service. It also serves the built web client from `wwwroot`.

**Stack:** .NET 10, minimal APIs, EF Core with SQL Server (row-level security), ASP.NET Core Identity with TOTP,
SignalR, OpenTelemetry, Serilog, PDFsharp/MigraDoc, xUnit v3 with Testcontainers.

Clean Architecture solution:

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
- SQL Server 2022+ — for development **SQL Server Express** `localhost\SQLEXPRESS` (database `APECTestDb`) is used; integration tests use LocalDB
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
created by the bootstrap flow.

## Authentication
- Access JWT (10 min) and rotating refresh token live only in HttpOnly, Secure, SameSite=Strict
  cookies (`as_access`, `as_refresh` on `/api/v1/auth`); no token is ever in a response body.
- CSRF: call `GET /api/v1/auth/csrf` once, then send the `XSRF-TOKEN` cookie value in the
  `X-XSRF-TOKEN` header on every POST/PUT/PATCH/DELETE.
- MFA (TOTP) is mandatory for Admin and Teacher; until enrolled they get a limited session that
  can only enroll. Temporary passwords give a limited session that can only change the password.
- First start: `GET /api/v1/setup/status` → `POST /api/v1/setup/admin` with the bootstrap secret.
  After that the endpoint is 404 forever; a filtered unique index allows only one Admin.

## Exam engine
- The server is the only authority for time, state and violations. Student API: `/api/v1/me/*`;
  exam session cookie `as_exam` (HttpOnly, `Path=/`) is required by every exam call and by the hub.
- Questions are served one at a time with per-attempt opaque option ids; keys never leave the server.
- Time per question = sum of server-side visits; every exam response carries `X-Server-Time`.
- SignalR hub `/hubs/exam`: one connection per attempt (a second tab = `MultipleSessions`), heartbeats
  every 5 s cross-checked against reported events.
- Background sweep (every `Exam:SweepIntervalSeconds`): auto-submit after deadline + 5 s grace,
  `TerminatedConnectionLost` after the test's heartbeat timeout. Safe with several instances
  (row lock per attempt).

## Teacher results and live controls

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

## AI gateway

The browser never talks to the AI service; the API queues jobs and calls it in the background.

- `POST /ai/import` (multipart `file`, `testId`, `suggestAnswers`, `defaultPoints`) → `202 {jobId}` for a draft test
  without attempts. Files ≤ 10 MB: `.pdf .docx .pptx .txt .xlsx .csv .png .jpg .jpeg`, verified by content (PDF/PNG/JPEG
  magic, strict UTF-8/UTF-16 text, OOXML `[Content_Types].xml` main part). Packages with > 1000 entries, an entry
  > 50 MB, > 100 MB in total, compression ratio > 100 or macros are rejected. Import files are deleted after 24 h.
- `GET /ai/jobs/{id}` — owner only; the import draft is returned, never inserted automatically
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
  HMAC-signed (`X-AS-KeyId/Timestamp/Nonce/Signature`), retry with jitter + circuit breaker. If the AI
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

## Question bank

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
  file's categories as subcategories. Calculated Moodle questions are converted (see Calculated questions below). APEC JSON is lossless; GIFT round-trips losslessly for what GIFT can
  express (ordering and multi-blank questions are skipped on export; metadata in `// [tag:…] [points:…]` comments).

## Calculated questions and per-question time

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

## Classroom sessions, networks, accommodations and test kinds

- **Test kinds** — `kind`: `Exam` | `Quiz` | `Practice`; `GET /api/v1/tests/kind-presets` gives the starting
  values (a missing `antiCheat` block takes the kind's preset). Exam: full lockdown, terminate at once, results after
  the test closes. Quiz: warn then terminate (2 warnings), review right after submitting. Practice: no lockdown, **no
  violations recorded**, unlimited attempts, every answer is final and comes back with instant feedback (correct
  option ids in the attempt's opaque ids, accepted answers, the explanation); practice attempts are `isPractice`,
  left out of statistics (`?includePractice=true` to include them), out of the module gradebook and out of AI
  analysis. Practice tests cannot use sessions or networks. The kind is locked once students took the test.
- **Networks** — Admin: `GET/POST /api/v1/admin/networks`, `PUT/DELETE /api/v1/admin/networks/{id}` (name +
  1–20 canonical CIDRs, IPv4/IPv6; host bits set or `/0` refused). Teachers list them (`GET /api/v1/networks`) and
  restrict a test with `allowedNetworkIds` (≤ 10). Start, resume and **every** exam request check the client address;
  leaving the networks during a running attempt is the violation `NetworkNotAllowed`. The address is the TCP peer,
  or `X-Forwarded-For` only from `ForwardedHeaders:KnownProxies` (one hop).
- **Eligibility** — `GET /api/v1/me/tests/{id}/eligibility`: `eligible`, the failing codes, kind, whether an access
  code / session is needed, the student's own window, duration and attempts left.
- **Classroom sessions** — teacher: `POST /api/v1/tests/{id}/sessions {room, lateJoinCutoffMinutes 0–60,
  requireSession, lateJoinTimeMode FromSessionStart|FromOwnStart}`, `GET …/sessions[/{sessionId}]`,
  `GET …/{sessionId}/pin` (6 digits, changes every 30 s), `POST …/{sessionId}/start|pause|resume|close` (pause takes an optional `{reason}`, ≤ 200 characters,
  shown to students and audited),
  `DELETE …/{sessionId}/participants/{studentId}` (lobby only). Student: `POST /api/v1/me/sessions/join {pin}`
  (current or previous step; 5 tries/min, 5-minute lock after 10 failures), `GET /api/v1/me/sessions/{id}`, hub
  `/hubs/lobby` (`JoinSession(id)` → `SessionChanged`, `Kicked`). "Start for everyone" creates every lobby attempt in
  one transaction with the same start time; the student's start call then receives its session token. Pause freezes
  the timers, hides questions (`ATTEMPT_PAUSED`) and counts no violations; the exam hub sends `SessionPaused`. Late
  joiners are accepted until the cutoff. The monitor hub sends `LobbyChanged`.
- **Accommodations and overrides** — Admin: `GET /api/v1/admin/accommodations`,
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

## Gradebook, documents, appeals, co-teachers and semesters

- **Semesters** — Admin: `GET/POST /api/v1/admin/academic-years`, `PUT/DELETE …/{id}`;
  `GET/POST /api/v1/admin/semesters`, `PUT/DELETE …/{id}`, `POST …/{id}/archive` (archives every module of the
  semester; archived semesters take no new modules: `SEMESTER_ARCHIVED`). Teachers: `GET /api/v1/semesters`. Every
  module belongs to a semester (`semesterId` on create/update; default: the open semester containing today);
  `GET /api/v1/modules?semesterId=` filters. The migration puts existing modules into the seeded "Autumn 2026".
- **Co-teachers** — `GET/POST /api/v1/modules/{id}/collaborators`, `PUT/DELETE …/{teacherId}` (owner only,
  ≤ 20). Roles and permissions:

  | Permission | Owner | Editor | Grader | Viewer |
  |---|---|---|---|---|
  | View module / results | ✓ | ✓ | ✓ | ✓ |
  | Edit content (tests, questions, sessions, overrides) | ✓ | ✓ | | |
  | Monitor (live, restore, force-end, add time) | ✓ | ✓ | | |
  | Grade (manual grading, regrade, gradebook, appeals) | ✓ | | ✓ | |
  | Manage module (edit / archive / delete / grading scale) | ✓ | | | |
  | Manage collaborators | ✓ | | | |

  Every teacher endpoint declares the permission it needs (`ModuleAccessRule`); `ModuleAccessFilter` answers
  `403 MODULE_PERMISSION_DENIED` when the caller has a role in the module that lacks it, and a teacher with no role
  still gets `404`. `ModuleDto.myRole` tells the frontend what to show. Row-level security V5 enforces the same.
- **Gradebook** — `GET /api/v1/modules/{id}/gradebook` (ViewResults): students × gradebook items with the
  counted percentage (`Best` | `Last` | `Average` of finished attempts; missing = 0 %), badges (`Missing`,
  `InProgress`, `PendingGrading`, `Violation`, `Terminated`, `AppealOpen`), the weighted total
  (Σ weight × % / Σ weight; a warning `GRADEBOOK_WEIGHTS_NOT_100` while weights do not sum to 100), the teacher
  adjustment and the final letter / GPA / traditional grade on the module's scale (default: Kazakhstan credit scale,
  95 → A, 90 → A−, …, 50 → D, < 50 → F). Grade permission: `PUT …/gradebook/items {items:[{testId, weight,
  aggregation}], gradingScaleId?}` (changing the scale needs the owner), `PUT …/gradebook/{studentId}
  {adjustedPercent?, comment, remove}`, `POST …/gradebook/items/{testId}/publish|unpublish`. Students see only
  published items: `GET /api/v1/me/gradebook`. `GET …/gradebook/export?lang=` → XLSX (rate limit `export`).
  Admin manages scales: `/api/v1/admin/grading-scales` (teachers: `GET /api/v1/grading-scales`).
- **Official documents** — PDFs in en/ru/kk (Noto Sans embedded, so Kazakh letters render everywhere):
  `POST /api/v1/tests/{id}/documents/exam-record?lang=` (exam record sheet with totals and signature lines),
  `POST /api/v1/modules/{id}/documents/student-result/{studentId}?testId=&lang=` (one test or the whole module with
  the final grade), `POST /api/v1/attempts/{id}/documents/incident-report?lang=` (timeline, the advisory AI analysis,
  the teacher's verdict, room for the student's explanation and the commission's signatures). Each PDF has a number
  (`ERS-yyyyMMdd-XXXXXXXX`), the issuer, the issue time and a QR code to the **anonymous, rate-limited**
  `GET /api/v1/documents/verify/{docId}` → `{valid, kind, issuedAt}` (nothing else). The PDF is stored with its
  SHA-256 for 30 days (`GET /api/v1/documents/{id}`; afterwards `DOCUMENT_EXPIRED`); the record and hash stay so the
  QR keeps verifying. Issuing is audited (`DOCUMENT_ISSUED`).
- **Appeals** — student: `POST /api/v1/me/attempts/{id}/appeals {questionId, text ≥ 20}` while the window is
  open (test `appealWindowDays`, default 3, 0 disables; it opens at the later of the attempt end and the test window
  end), `GET …/appeals`. Teacher: `GET /api/v1/tests/{id}/appeals?status=Open|Accepted|Rejected` (ViewResults),
  `POST /api/v1/appeals/{id}/resolve {decision: Accept|Reject, reply, regrade?:{points}}` (a rejection needs a reply;
  an accepted appeal with `regrade` regrades the attempt) and `POST /api/v1/tests/{id}/appeals/accept-for-all
  {questionId, reply}` (full credit on that question for every finished attempt, open appeals on it accepted).
  Students are notified through the notification outbox.
- New codes: `MODULE_PERMISSION_DENIED`, `MODULE_SEMESTER_REQUIRED`, `ACADEMIC_YEAR_DATES_INVALID`,
  `ACADEMIC_YEAR_IN_USE`, `ACADEMIC_YEAR_NAME_INVALID`, `ACADEMIC_YEAR_NAME_TAKEN`, `ACADEMIC_YEAR_NOT_FOUND`,
  `SEMESTER_ARCHIVED`, `SEMESTER_DATES_INVALID`, `SEMESTER_IN_USE`, `SEMESTER_NAME_INVALID`, `SEMESTER_NAME_TAKEN`,
  `SEMESTER_NOT_FOUND`, `SEMESTER_OUTSIDE_YEAR`, `SEMESTER_TERM_INVALID`, `SEMESTER_YEAR_LOCKED`,
  `SEMESTER_YEAR_REQUIRED`, `COLLABORATOR_EXISTS`, `COLLABORATOR_IS_OWNER`, `COLLABORATOR_LIMIT`,
  `COLLABORATOR_NOT_FOUND`, `COLLABORATOR_ROLE_INVALID`, `COLLABORATOR_TEACHER_NOT_FOUND`,
  `COLLABORATOR_TEACHER_REQUIRED`, `GRADEBOOK_ADJUSTMENT_INVALID`, `GRADEBOOK_AGGREGATION_INVALID`,
  `GRADEBOOK_COMMENT_REQUIRED`, `GRADEBOOK_ITEMS_LIMIT`, `GRADEBOOK_ITEM_NOT_FOUND`,
  `GRADEBOOK_STUDENT_NOT_IN_MODULE`, `GRADEBOOK_TEST_DUPLICATE`, `GRADEBOOK_TEST_INVALID`, `GRADEBOOK_WEIGHT_INVALID`,
  `GRADING_SCALE_BANDS_INVALID`, `GRADING_SCALE_IN_USE`, `GRADING_SCALE_IS_DEFAULT`, `GRADING_SCALE_NAME_INVALID`,
  `GRADING_SCALE_NAME_TAKEN`, `GRADING_SCALE_NOT_FOUND`, `APPEAL_WINDOW_CLOSED`, `APPEALS_DISABLED`,
  `APPEAL_ALREADY_OPEN`, `APPEAL_ALREADY_RESOLVED`, `APPEAL_NOT_FOUND`, `APPEAL_QUESTION_UNKNOWN`,
  `APPEAL_REVIEW_NOT_VISIBLE`, `APPEAL_TEXT_INVALID`, `APPEAL_REPLY_REQUIRED`, `APPEAL_REGRADE_ON_REJECT`,
  `APPEAL_QUERY_INVALID`, `GRADE_POINTS_INVALID`, `TEST_APPEAL_WINDOW_INVALID`, `DOCUMENT_NOT_FOUND`,
  `DOCUMENT_EXPIRED`, `DOCUMENT_STUDENT_NOT_IN_MODULE`, `DOCUMENT_QUERY_INVALID`.

## Notifications, settings, observability and compliance

- **Notifications** — events are written to `OutboxMessages` in the same transaction as the change that raised
  them (`INotificationPublisher.Publish` before `SaveChanges`). `OutboxDispatcherService` delivers them at least once
  (every 2 s, batches of 50, back-off 2ⁿ s up to 1 h, dead-letter after 10 failures); consumers are idempotent
  (unique `(SourceMessageId, UserId)` for in-app rows, `NotificationDeliveries` for e-mail), so a repeated dispatch
  never duplicates. Events: `GradesPublished`, `AppealCreated`, `AppealResolved`, `AttemptTerminated`,
  `AccessRestored`, `TestOpened`, `AiJobCompleted`, `AccountCreated`, `DataRequestCompleted`, `ViolationAlert`.
  Payloads carry ids only. Channels: in-app (SignalR `/hubs/notifications` → `Notification(dto, unread)`,
  `Unread(n)`) and e-mail (MailKit, en/ru/kk text + HTML, no tracking; needs the `EmailNotifications` flag, the
  `Email.Enabled` setting and an `Smtp` section). `GET /api/v1/me/notifications?page&pageSize&unreadOnly`,
  `POST …/{id}/read`, `POST …/read-all`, `GET|PUT /api/v1/me/notification-preferences` (in-app on by default except
  `ViolationAlert`; e-mail opt-in).
- **Settings and feature flags** — Admin: `GET /api/v1/admin/settings`, `PUT …/{key} {value}` (empty value →
  default), `POST /api/v1/admin/settings/email/test` (sends a test e-mail to the calling admin; `EMAIL_TEST_SENT` /
  `EMAIL_TEST_FAILED` audited), `GET /api/v1/admin/features`, `PUT …/{name} {enabled}`; both audited with before/after
  (`SETTING_CHANGED`, `FEATURE_FLAG_CHANGED`). Keys: `College.*` (name, legal name, address, BIN, contacts, logo,
  time zone), `Grading.DefaultScaleId`, `Retention.*`, `Ai.Enabled`, `Ai.DailyQuotaPerTeacher`,
  `Exam.DefaultHeartbeatTimeout`, `Privacy.PolicyVersion`, `Email.Enabled`. Flags (Microsoft.FeatureManagement with a
  database provider): `AiQuestionGeneration`, `AiTranslation`, `AiQualityReview`, `AiEssayAssist` (off),
  `ExamSessions`, `QtiImport`, `EmailNotifications` (off). A disabled feature answers `403 FEATURE_DISABLED`;
  `Ai.Enabled=false` switches off every AI endpoint and AI flag. `GET /api/v1/features` lists the enabled ones;
  anonymous `GET /api/v1/about` gives the public business details.
- **Observability** — OpenTelemetry traces (ASP.NET Core, HttpClient incl. the AI service, SqlClient,
  SignalR), metrics (`apec_attempts_active`, `apec_attempts_terminated{reason}`, `apec_violations{type}`,
  `apec_answer_save_duration_ms`, `apec_ai_jobs{status}`, `apec_notifications_delivered{channel}`,
  `apec_outbox_failures{dead}` plus runtime/HTTP) and logs over OTLP when `OTEL_EXPORTER_OTLP_ENDPOINT` (or
  `Observability:OtlpEndpoint`) is set. The outbox stores the W3C `traceparent`, so a delivery continues the trace of
  the request that raised it. Dev: Aspire dashboard (`deploy/docker-compose.override.yml`); production:
  `deploy/observability/` (collector, Prometheus, Tempo, Loki, Grafana with 2 dashboards and 5 alert rules).
- **Compliance** — [docs/COMPLIANCE.md](docs/COMPLIANCE.md). Privacy notice per version and language
  (Admin `GET /api/v1/admin/legal/privacy`, `PUT …/{version}/{language} {title, body}`, frozen once anyone consented;
  public `GET /api/v1/legal/privacy?lang&version`). When `Privacy.PolicyVersion` is raised every user gets
  `403 CONSENT_REQUIRED` until `POST /api/v1/me/consent {version, language}` (exam-taking routes are exempt so a
  running exam is never interrupted). Data requests: `GET|POST /api/v1/me/data-requests {kind: Export|Erase}`, Admin
  `POST /api/v1/admin/users/{id}/data-requests`, `GET /api/v1/admin/data-requests?status`, `POST …/{id}/process`,
  `POST …/{id}/reject {reason}`. An export is a zip (`data.json`, `summary.pdf`, `README.txt`) behind a one-time
  token link `GET /api/v1/data-exports/{token}` (the person or the Admin, 24 h). Erasure anonymises the identity, or is
  completed as `Restricted` when exam records the college must keep refer to the person. All steps are audited, as
  are views of another person's results (`RESULT_VIEWED`) and incident reports (`INCIDENT_REPORT_VIEWED`).
- New codes: `FEATURE_DISABLED`, `FEATURE_NOT_FOUND`, `FEATURE_NAME_INVALID`, `SETTING_NOT_FOUND`,
  `SETTING_KEY_INVALID`, `SETTING_VALUE_INVALID`, `SETTING_VALUE_OUT_OF_RANGE`, `SETTING_VALUE_TOO_LONG`,
  `SETTING_GRADING_SCALE_UNKNOWN`, `PRIVACY_POLICY_TEXT_MISSING`, `PRIVACY_POLICY_NOT_PUBLISHED`, `CONSENT_REQUIRED`,
  `CONSENT_VERSION_MISMATCH`, `CONSENT_VERSION_INVALID`, `LANGUAGE_UNSUPPORTED`, `LEGAL_DOCUMENT_NOT_FOUND`,
  `LEGAL_VERSION_IN_USE`, `LEGAL_VERSION_INVALID`, `LEGAL_LANGUAGE_INVALID`, `LEGAL_TITLE_INVALID`,
  `LEGAL_BODY_INVALID`, `NOTIFICATION_NOT_FOUND`, `NOTIFICATION_TYPE_UNKNOWN`, `NOTIFICATION_PREFERENCES_DUPLICATE`,
  `NOTIFICATION_PREFERENCES_TOO_MANY`, `DATA_REQUEST_NOT_FOUND`, `DATA_REQUEST_NOT_PENDING`,
  `DATA_REQUEST_ALREADY_OPEN`, `DATA_EXPORT_UNAVAILABLE`, `DATA_ERASE_ADMIN_FORBIDDEN`.

## AI gateway extensions

Five more AI job types on the same queue, HMAC signing, callback and pseudonymiser as the import and analysis jobs. Every endpoint is
Teacher + MFA, behind its feature flag (`403 FEATURE_DISABLED`), the `ai` rate limit and the daily quota, and only
queues a job: `202 {jobId, quotaUnits}` with `Location: /api/v1/ai/jobs/{id}`. Results are suggestions a teacher
reviews; nothing is inserted or graded automatically.

| Endpoint | Flag | Permission | Sent to the AI service | Result |
|---|---|---|---|---|
| `POST /ai/generate-questions` (multipart: `file` ≤ 10 MB PDF/DOCX/PPTX/TXT, `testId` or `bankCategoryId`, `count` 1–50, `types`, `difficultyMix` JSON `{easy, medium, hard}` = 100, `language`, `topicHint` ≤ 200) | `AiQuestionGeneration` | EditContent (draft test without attempts) or an editable bank category | the file and the parameters | import draft with `sourceQuote` and `bloomLevel` per question |
| `POST /ai/translate {testId \| questionIds[], targetLanguage}` | `AiTranslation` | EditContent | question content only (no draw-pool questions) | draft in the target language; `POST /ai/jobs/{id}/translated-test {title?, questions}` creates a NEW draft test |
| `POST /ai/quality-review {testId}` | `AiQualityReview` | ViewResults | questions + aggregated item statistics (p, D, point-biserial, option counts, median time) | `QualityReport`: `GET /tests/{id}/quality-reports`, `GET /quality-reports/{id}` |
| `POST /ai/essay-assist {testId, questionId, attemptIds?}` | `AiEssayAssist` (off by default) | Grade | the question, its rubric and scrubbed, pseudonymised essays (≤ 100) | `EssaySuggestion`s: `GET /tests/{id}/essay-suggestions?questionId`, `POST /essay-suggestions/{id}/accept {points?, comment?}` |
| `POST /ai/calculated-variants {questionId}` | `AiQuestionGeneration` | EditContent | the numeric question (text, value, tolerance, unit) | a validated calculated definition; preview it with `POST /questions/calculated/preview` |

- **Quota units** — generation and translation use 1 unit per started 10 questions, essay assist 1 per started 5
  essays, everything else 1; the daily budget (`Ai.DailyQuotaPerTeacher`, default 100) is the sum of units. Every
  answer of an AI endpoint carries `X-AI-Quota-Remaining`; a request larger than what is left is refused with
  `429 AI_QUOTA_INSUFFICIENT` (`AI_QUOTA_EXCEEDED` when nothing is left).
- **Request bodies** of JSON jobs are built in the teacher's own request (permissions and row-level security apply,
  essays already scrubbed), stored in `AiJobs.RequestJson` until dispatch and erased when the job ends.
- **Generated and translated questions** go through `POST /tests/{id}/questions/bulk {questions, source}` (source
  `AiImport`, `AiGenerated` or `AiTranslated`) or a bank insert with `source`, with the full question validation;
  `Question.Source` records where each one came from.
- **Translation** cannot change scoring: type, points, difficulty, which options are correct and every answer key
  without text come from the original (warnings `OPTIONS_NOT_TRANSLATED`, `ANSWER_KEY_NOT_TRANSLATED`,
  `PLACEHOLDERS_MISSING`). The source test is never changed.
- **Essay assist** — see [docs/COMPLIANCE.md](docs/COMPLIANCE.md) §1. Suggested points are clamped to
  `[0, max]` and rounded to 0.5; justifications ≤ 600 characters, plain text. Accepting runs the normal manual
  grading with the teacher's points and the teacher's own comment (never the AI justification), once
  (`ESSAY_SUGGESTION_ALREADY_ACCEPTED`), audited `ESSAY_SUGGESTION_ACCEPTED`.
- **Audit** — every request is audited as `AI_REQUESTED` with the type, target, size and units, never the content;
  `AI_TRANSLATION_APPLIED` when a translation becomes a test.
- New codes: `AI_QUOTA_INSUFFICIENT`, `AI_TARGET_REQUIRED`, `AI_TARGET_NOT_FOUND`, `AI_DIFFICULTY_MIX_INVALID`,
  `AI_QUESTION_NOT_FOUND`, `AI_QUESTIONS_MIXED_TESTS`, `AI_NOTHING_TO_TRANSLATE`, `AI_TRANSLATION_SAME_LANGUAGE`,
  `AI_QUESTION_NOT_ESSAY`, `AI_NO_ESSAYS`, `AI_TOO_MANY_ESSAYS`, `AI_QUESTION_NOT_NUMERIC`, `AI_TEST_HAS_NO_QUESTIONS`,
  `AI_JOB_NOT_READY`, `AI_JOB_TYPE_MISMATCH`, `QUALITY_REPORT_NOT_FOUND`, `ESSAY_SUGGESTION_NOT_FOUND`,
  `ESSAY_SUGGESTION_ALREADY_ACCEPTED`, `ESSAY_SUGGESTION_POINTS_INVALID`, `QUESTION_SOURCE_INVALID`.

## Legal, privacy and compliance

Details in [docs/COMPLIANCE.md](docs/COMPLIANCE.md) §3 and §8–§12.

- **Legal documents** — Privacy, Terms and Cookies per version and language (en/ru/kk), written in Markdown, rendered
  server-side to sanitised HTML (Markdig with raw HTML off + HtmlSanitizer allow-list; links https/mailto only).
  Admin: `GET /admin/legal/{kind}`, `PUT /admin/legal/{kind}/{version}/{language} {title, body}`,
  `POST /admin/legal/{kind}/{version}/publish`. Publishing Privacy or Terms forces every user to accept again
  (`403 CONSENT_REQUIRED`, `POST /me/consent {version, language, kind}`); published versions are frozen
  (`LEGAL_VERSION_IN_USE`). Public, anonymous, cacheable (`Cache-Control: public, max-age=300`):
  `GET /legal/{kind}?lang=`, `GET /legal/{kind}/versions`, `GET /legal/cookies/registry`, `GET /legal/third-party`.
- **Draft templates** in three languages are seeded on start-up (version 1, unpublished) with placeholders
  `{{College.LegalName}}`, `{{College.Address}}`, `{{College.Bin}}`, `{{College.DpoContact}}`, … filled from settings
  at render time (`[not set: Key]` when empty), the academic-integrity rules generated from the anti-cheat defaults and
  the statement that the service is free. Admin responses carry `needsLegalReview` and the notice
  "Have these texts reviewed by the college's lawyer".
- **Cookie registry** (`CookieRegistry`): every cookie the API sets, strictly necessary only. A unit test fails if
  another category appears; `ApiClient` fails any integration test whose response sets an unregistered cookie.
- **Business details** — settings `College.LegalName`, `ShortName`, `Address`, `Bin` (12 digits), `ContactEmail`,
  `ContactPhone`, `DpoName`, `DpoEmail`, `SupportEmail`; `GET /about`; a start-up warning and
  `missingBusinessDetails` on `GET /admin/overview` while required ones are empty.
- **Minors** — `isMinor` on user create/edit and the bulk-import column `IsMinor` (yes/no in en/ru/kk). A minor without
  recorded guardian consent cannot sign in (`403 GUARDIAN_CONSENT_REQUIRED`, audited). Admin:
  `GET /admin/guardian-consents/missing`, `GET|PUT /admin/guardian-consents/{studentId} {documentRef}`,
  `POST …/{studentId}/revoke {reason}` (ends sessions), `POST /admin/guardian-consents/import` (CSV
  `UserName,DocumentRef`). Teachers see only `canSignIn` on module students.
- **Data minimisation** — `[PersonalData(Purpose, Retention)]` on every personal field; `docs/DATA_INVENTORY.md` is
  generated by `dotnet run --project tools/DataInventory` and a unit test fails when it is stale or when a property
  name matches `Birth|Iin|Phone|Address|Passport|Photo|Location` without an allow-list entry.
- **E-mail** — `List-Unsubscribe` (https + mailto) and `List-Unsubscribe-Post: List-Unsubscribe=One-Click` on
  notification e-mails, a localised footer with business details, "Manage notifications" and an unsubscribe link
  (HMAC token, 60 days). `GET /email/unsubscribe?t=` only shows a confirmation page; `POST` unsubscribes without login
  (CSRF-exempt by design, idempotent, audited `EMAIL_UNSUBSCRIBED`). Transactional e-mails carry only the manage link.
- **Data requests** — `POST /me/data-requests {kind, note?}` once a day (`429 DATA_REQUEST_RATE_LIMITED`); `dueAt`
  = created + `Privacy.DataRequestDueWorkingDays` (default 10 working days); `explanation` in the user's language.
  Erasure always anonymises the person; official records stay linked to the anonymous identity.
- **Uploads and accessibility** — image uploads need `rightsConfirmed=true` (`RIGHTS_CONFIRMATION_REQUIRED`); a
  question with an image needs alt text of 5–250 characters (`IMAGE_ALT_TEXT_REQUIRED`); importers store a placeholder
  with the warning `IMAGE_ALT_TEXT_MISSING` and publishing is blocked until the teacher writes it.
- **CI** (`/.github/workflows/compliance.yml`) — CycloneDX SBOMs (.NET, npm, Python), licence gate
  (`tools/licence_gate.py`, exceptions in `docs/LICENSE_EXCEPTIONS.md`), `THIRD_PARTY_NOTICES.md` regenerated from
  the SBOMs, and the banned-phrase scan (`tools/banned_phrases.py`, `tools/banned-phrases.txt`,
  [docs/UX_COPY_RULES.md](docs/UX_COPY_RULES.md)). Sub-processors: [docs/SUBPROCESSORS.md](docs/SUBPROCESSORS.md).
- New codes: `LEGAL_KIND_UNKNOWN`, `GUARDIAN_CONSENT_REQUIRED`, `GUARDIAN_CONSENT_NOT_MINOR`, `GUARDIAN_CONSENT_NOT_ON_FILE`,
  `MINOR_ONLY_FOR_STUDENTS`, `IS_MINOR_INVALID`, `DATA_REQUEST_RATE_LIMITED`, `UNSUBSCRIBE_TOKEN_INVALID`,
  `RIGHTS_CONFIRMATION_REQUIRED`, `IMAGE_ALT_TEXT_REQUIRED` (an invalid BIN is the usual setting validation error).

## Security
The 20 controls, where each is implemented and which tests prove it: [docs/SECURITY.md](docs/SECURITY.md).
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
See [../CONTRIBUTING.md](../CONTRIBUTING.md). Highlights: warnings are errors, analyzers (NetAnalyzers,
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
