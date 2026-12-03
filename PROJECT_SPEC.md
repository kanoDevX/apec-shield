# APEC Shield — Master Project Specification

> **This file is the single source of truth.** Attach it to EVERY generation prompt in
> `backend_implementation/`, `frontend_implementation/` and `ai_features_implementation/`.
> If a prompt and this spec disagree, this spec wins. If something is missing here,
> the generator must choose the most secure, simplest option and document it.

---

## 1. Product summary

**APEC Shield** is a secure online assessment platform for **APEC Petrotechnic Higher College**
(Kazakhstan). Teachers build subject **Modules** that contain **Tests**, assign each module to a
list of students, set time limits and the test language, and review results. Students take
tests in a **full-screen lockdown** page; leaving the test (switching tab, leaving the window,
exiting full-screen, minimizing/closing the browser) **ends the attempt automatically and
marks it as a violation**. Teachers can **restore access** when the termination was an
accident. The server records **how long each student spent on every question**. A teacher-only
**AI assistant** imports questions from uploaded files and analyses answer timing to flag
possible cheating.

**Primary goal:** minimize cheating. **Secondary goal:** be simple, complete and clear for
teachers who are not technical.

**Database (decided):** a dedicated MS SQL Server database for APEC Shield. Direct integration with the college's own database is planned **later** and is out of scope for now — do not design or build it.

**Out of scope (decided):** Safe Exam Browser, college database integration (later), webcam/microphone proctoring, screen recording,
mobile native apps, payments, public self-registration.

---

## 2. System topology

```
 Browser (React SPA, same origin)
   │  HTTPS, HttpOnly cookies, CSRF header
   ▼
 ASP.NET Core API (.NET 10)  ── serves built SPA from wwwroot in production
   │  ├─ REST  /api/v1/...
   │  ├─ SignalR /hubs/exam  (student exam session: heartbeat, violations)
   │  └─ SignalR /hubs/monitor (teacher live monitoring)
   │
   ├──► MS SQL Server 2022+  (EF Core 10, Row-Level Security)
   │
   └──► AI Service (Python 3.12, FastAPI)  — PRIVATE network only, never exposed to browser
          │  HMAC-signed requests both ways (API→AI and AI→API callbacks)
          └──► OpenRouter API (https://openrouter.ai/api/v1) — free models
```

Rules:
- The browser talks **only** to the ASP.NET Core API (same origin). It never calls the AI
  service or OpenRouter directly. No API keys ever reach the browser.
- The AI service **never** connects to SQL Server. It receives data from the API, returns results.
- All timestamps are stored in **UTC** (`datetime2`, `DateTimeOffset` in C#). Display uses the
  college time zone **`Asia/Almaty`** (configurable) or the browser's zone.
- All IDs are **GUIDs** (sequential GUIDs for clustered keys, e.g. `NEWSEQUENTIALID()` /
  EF value generator). IDs are not a security control; ownership checks are mandatory.

---

## 3. Roles & permissions

| Capability | Admin (exactly one) | Teacher | Student |
|---|---|---|---|
| Create/disable Teacher & Student accounts, reset passwords, unlock | ✅ | ❌ | ❌ |
| Bulk-import students (CSV/XLSX) and print one-time credential slips | ✅ | ❌ | ❌ |
| Manage student groups (e.g. `NGD-23-1`) | ✅ | read-only | ❌ |
| View audit log, system health | ✅ | ❌ | ❌ |
| Transfer module ownership between teachers | ✅ | ❌ | ❌ |
| Create/edit/archive own Modules, Tests, Questions | ❌* | ✅ (own only) | ❌ |
| Assign students/groups to own modules | ❌* | ✅ | ❌ |
| Use AI assistant (import, integrity analysis) | ❌ | ✅ | ❌ (never) |
| Live-monitor, restore access, force-end, add time, grade essays | ❌* | ✅ (own tests) | ❌ |
| See results & reports | read-only all | own tests | own results only, as allowed by test settings |
| Take tests | ❌ | ❌ (has "Preview" mode that saves nothing) | ✅ (assigned only) |

\* Admin is an account manager, not a content owner. Admin may **view** content read-only for support.

- There is **exactly one Admin**. It is created at first start-up from a one-time bootstrap
  secret (see §10, "Default credentials"). The UI/API has no way to create a second Admin.
- Authorization is **always enforced on the server** (policy-based + resource ownership checks
  + SQL Server RLS). Hiding buttons in the UI is only UX.

---

## 4. Domain model (logical)

| Entity | Key fields | Notes |
|---|---|---|
| **User** (ASP.NET Core Identity) | Id, UserName (login), FullName, Role (Admin/Teacher/Student), PreferredLanguage (`en`/`ru`/`kk`), IsActive, MustChangePassword, LastLoginAt, CreatedAt | Email optional (students may have none). MFA (TOTP) via Identity. |
| **StudentGroup** | Id, Name (unique), AdmissionYear, IsArchived | e.g. "NGD-23-1" |
| **StudentGroupMember** | GroupId, StudentId | a student belongs to 0..1 active group |
| **Module** | Id, OwnerTeacherId, SubjectName, Code, Description, IsArchived, CreatedAt, RowVersion | "Subject" container |
| **ModuleStudent** | ModuleId, StudentId, AssignedAt, AssignedBy, SourceGroupId? | access list. Adding a group = inserting its current members (snapshot); UI offers "sync group" |
| **Test** | Id, ModuleId, Title, Description, Instructions, **Language** (`en` default/`ru`/`kk`), Status (Draft/Published/Closed/Archived), DurationMinutes, AvailableFrom, AvailableUntil, MaxAttempts (default 1), ShuffleQuestions, ShuffleOptions, QuestionsPerAttempt (null = all), NavigationMode (Free/Linear), ResultVisibility (Hidden/ScoreOnly/ScoreAndReview — after test closes), PassingPercent, AccessCode (optional, hashed), **AntiCheat settings** (see §6), RowVersion | Questions are locked once any attempt exists; teacher can duplicate the test |
| **Question** | Id, TestId, Type, Text (sanitized rich text), ImageFileId?, ImageAltText?, Points, OrderIndex, Difficulty (Easy/Medium/Hard), Explanation?, AnswerKeyJson, Source (Manual/AiImport), AiConfidence? | types in §5 |
| **QuestionOption** | Id, QuestionId, Text, IsCorrect, OrderIndex | for choice/ordering types |
| **Attempt** | Id, TestId, StudentId, AttemptNumber, Status (§6.4), StartedAt, DeadlineAt, SubmittedAt, EndedReason, Score, MaxScore, Percent, GradingStatus (Auto/PendingManual/Graded), ExamSessionTokenHash, StartIpHash, StartUserAgent, ViolationCount, WarningCount, RemainingSecondsAtEnd, RestoreCount, RowVersion | one row per attempt |
| **AttemptQuestion** | AttemptId, QuestionId, Position, OptionOrderJson, AnswerJson, AnsweredAt, AnswerChangeCount, TotalTimeMs, VisitCount, FirstViewedAt, IsCorrect?, PointsAwarded?, TeacherComment? | per-attempt order & answers; **never** contains the answer key when sent to the student |
| **QuestionVisit** | Id, AttemptId, QuestionId, EnteredAt (server), LeftAt (server), DurationMs | the timing source of truth |
| **ViolationEvent** | Id, AttemptId, Type (§6.2), ClientTimestamp, ServerTimestamp, DurationMs?, DetailsJson (small, sanitized), ActionTaken (Logged/Warned/Terminated) | append-only |
| **AccessRestoration** | Id, AttemptId, TeacherId, Mode (ResumeSameAttempt/GrantNewAttempt), ExtraMinutes, Reason (required), CreatedAt | audited |
| **IntegrityReport** | Id, AttemptId?, TestId, Kind (Attempt/Cohort), RiskScore 0–100, RiskLevel (Low/Medium/High), SignalsJson, SummaryText, Language, ModelUsed, GeneratedAt, TeacherVerdict (None/Cleared/Confirmed), ReviewedAt | advisory only |
| **AiJob** | Id, Type (QuestionImport/AttemptAnalysis/CohortAnalysis), RequestedById, TestId?, Status (Queued/Processing/Completed/Failed), InputFileId?, ResultJson?, ErrorCode?, ModelUsed?, CreatedAt, CompletedAt | async jobs |
| **StoredFile** | Id, OwnerId, Purpose (QuestionImage/AiImport/BulkImport), OriginalFileName (sanitized), StoredName (random), DetectedContentType, SizeBytes, Sha256, CreatedAt | stored outside web root |
| **RefreshToken** | Id, UserId, TokenHash, FamilyId, ExpiresAt, CreatedAt, CreatedIpHash, RevokedAt?, ReplacedById? | rotation + reuse detection |
| **AuditLog** | Id, ActorId?, Action, EntityType, EntityId, IpHash, At, DetailsJson | append-only, no secrets/PII beyond IDs |

---

## 5. Question types

| Type | Student answer | Auto-graded | AnswerKeyJson example |
|---|---|---|---|
| `SingleChoice` | one option id | ✅ | options carry `IsCorrect` |
| `MultipleChoice` | set of option ids | ✅ partial credit: `max(0, (correct − wrong) / totalCorrect) × points` (configurable: all-or-nothing) | options carry `IsCorrect` |
| `TrueFalse` | bool | ✅ | `{ "value": true }` |
| `ShortAnswer` | text ≤ 200 chars | ✅ normalized compare (trim, case-fold, collapse spaces, optional ignore diacritics) against accepted list | `{ "accepted": ["Darcy's law","Darcy law"], "caseSensitive": false }` |
| `Numeric` | number | ✅ with tolerance | `{ "value": 9.81, "tolerance": 0.05, "unit": "m/s²" }` |
| `FillInTheBlanks` | text per blank | ✅ per blank | `{ "blanks": [{"id":"b1","accepted":["porosity"]}] }`, text uses `[[b1]]` |
| `Matching` | pairs left→right | ✅ per pair | `{ "pairs": [{"left":"…","right":"…"}] }` (right side shuffled) |
| `Ordering` | ordered option ids | ✅ exact, or per-position partial | option `OrderIndex` = correct order |
| `Essay` (open question) | text ≤ 5000 chars | ❌ manual grading by teacher | `{ "rubric": "…", "maxWords": 300 }` |
| `Calculated` (Phase 2, §13 F05) | number | ✅ with tolerance, against the value computed from this attempt's variables | `{ "variables": [{"name":"rho","min":1.05,"max":1.40,"step":0.01,"decimals":2},{"name":"h","min":1000,"max":3000,"step":50,"decimals":0}], "formula": "0.0981 * rho * h", "tolerance": {"type":"relative","value":0.01}, "unit": "bar" }` |

---

## 6. Exam engine & anti-cheating (core requirement)

### 6.1 Test anti-cheat settings (per test, teacher-editable, safe defaults)
| Setting | Default | Meaning |
|---|---|---|
| `ViolationMode` | `TerminateImmediately` | alternative: `WarnThenTerminate` with `MaxWarnings` (1–3) |
| `RequireFullscreen` | `true` | questions are never rendered outside full-screen |
| `BlurToleranceMs` | `1500` | window-blur shorter than this (OS notification, antivirus popup) is logged as `BriefFocusLoss`, not a violation. `0` = strict |
| `BlockClipboard` | `true` | copy/cut/paste/context-menu/drag prevented and logged |
| `BlockExtendedDisplay` | `false` | if `screen.isExtended === true` (Chromium) the start is blocked; otherwise only a warning |
| `HeartbeatTimeoutSeconds` | `20` | no heartbeat → attempt ends as `TerminatedConnectionLost` |
| `ShowViolationRulesBeforeStart` | `true` | student must tick "I understand" |

### 6.2 Violation types
`TabHidden` (visibilitychange→hidden), `WindowBlur` (blur > tolerance), `FullscreenExit`,
`PageUnload` (pagehide/beforeunload, sent with `navigator.sendBeacon`), `MultipleSessions`
(second tab/device/hub connection for the same attempt), `HeartbeatLost` (server-detected),
`ExtendedDisplay`, `BlockedShortcut` (F12, Ctrl+Shift+I/J/C, Ctrl+U/P/S, PrintScreen — logged
only), `ClipboardAttempt` (logged only), `ClientTampering` (impossible client state, e.g.
answers while hub reports hidden — server-detected), `DevToolsSuspected` (logged only, heuristic).

**Terminating** types (per ViolationMode): `TabHidden`, `WindowBlur`, `FullscreenExit`,
`PageUnload`, `MultipleSessions`, `HeartbeatLost`, `ClientTampering`, `NetworkNotAllowed` (Phase 2, F08).
**Log-only** types: `BriefFocusLoss`, `BlockedShortcut`, `ClipboardAttempt`, `DevToolsSuspected`,
`ExtendedDisplay` (unless BlockExtendedDisplay), and server-detected signals for AI analysis:
`NetworkChanged` (IP/User-Agent changed), `AnswerTooFast` (saved < 1 s after a long question was
served), `UnservedQuestionAnswer` (answer for a position that was not opened), `ClockDrift`
(client clock differs > 2 min).

### 6.3 Session rules (server is the authority)
1. Start requires: authenticated Student, assigned to the module, test `Published`, now within
   `[AvailableFrom, AvailableUntil]`, attempts left, access code (if set), no other active attempt.
2. On start the server creates the Attempt, computes `DeadlineAt = min(now + Duration, AvailableUntil)`,
   generates a random **exam session token** (256-bit), stores its SHA-256 hash and sets it in an
   attempt-scoped **HttpOnly, Secure, SameSite=Strict** cookie `as_exam`. Every exam request must
   carry it.
3. The client opens one SignalR connection to `/hubs/exam`. **Only one connection per attempt is
   allowed**; a second connection → `MultipleSessions` (terminate) on both.
4. Heartbeat every **5 s**: `{ visible, focused, fullscreen, questionPosition, clientTime }`.
   The server tracks `LastHeartbeatAt`; a background service ends attempts with stale heartbeats.
5. Questions are served **one at a time** (`GET …/questions/{position}`), without answer keys,
   with per-attempt shuffled order and option order. The full test never exists in the browser.
6. Answers are auto-saved (debounced) and stamped with **server time**. Late answers
   (after `DeadlineAt` + 5 s network grace) are rejected.
7. Timing: entering a question opens a `QuestionVisit`, leaving closes it. `TotalTimeMs` per
   question = sum of visit durations, computed on the server.
8. The timer shown in the browser is derived from server `DeadlineAt` and server-time offset.
   Changing the PC clock or reloading has no effect.
9. A background service auto-submits expired attempts (`AutoSubmittedTimeout`) and grades them.
10. Reload/navigation away from the exam page is treated as `PageUnload` (terminate).

### 6.4 Attempt status machine
```
InProgress ──submit──────────────► Submitted
InProgress ──deadline────────────► AutoSubmittedTimeout
InProgress ──terminating violation► TerminatedViolation      (flag: cheating suspected)
InProgress ──heartbeat lost──────► TerminatedConnectionLost (flag: needs review, not "cheating")
InProgress ──teacher force-end───► TerminatedByTeacher
InProgress ⇄ Paused                (Phase 2, F07: teacher pauses a classroom session; timer frozen, no violations)
Terminated* ──teacher Restore(Resume)──► ResumeAllowed ──student re-enters──► InProgress
                                          (new session token; DeadlineAt = now + RemainingSecondsAtEnd + ExtraMinutes)
Terminated* ──teacher Restore(NewAttempt)──► old attempt Voided, +1 allowed attempt for that student
```
- Answers given before termination are kept. Terminated attempts are graded but shown with a red
  "Violation" badge; the teacher decides what counts.
- Every restore requires a reason and is written to `AccessRestoration` + `AuditLog`.

### 6.5 Honest limitations (show in teacher help page)
A web page cannot physically stop a phone, a second computer, or a person next to the student.
It detects leaving the page and ends the test. Remaining risks are reduced by: short time limits,
random question/option order, question pools (`QuestionsPerAttempt`), one-question-at-a-time
delivery, watermark (student name + time) over the exam, and AI timing analysis.

---

## 7. AI assistant (teachers only)

1. **Question import:** teacher uploads PDF / DOCX / TXT / XLSX / CSV (≤ 10 MB, ≤ 50 pages) or
   JPG/PNG (OCR via a vision-capable free model, optional). The AI service extracts text, detects
   questions of all types from §5, options, marked correct answers, points; returns a **draft**
   with per-question confidence and warnings. The teacher reviews/edits in the builder and clicks
   "Insert". **AI never publishes and never invents correct answers** unless the teacher enables
   "Suggest answers" (then marked `AI-suggested`, must be confirmed).
2. **Integrity analysis:** after an attempt ends (automatic, queued) or on demand. Deterministic
   statistics in Python compute signals (too-fast answers vs. reading time and cohort median,
   long idle then correct hard answer, uniform timing, answer-change patterns, violations,
   identical wrong-answer patterns between students, similar essay text, synchronized answer
   timestamps). The LLM only writes a short explanation **in the teacher's language** from those
   computed signals. Output: RiskScore 0–100 + Low/Medium/High + signal list. **Advisory only —
   never auto-punishes.**
3. Privacy: data sent to OpenRouter is **pseudonymized** (no names, logins, IPs). Free OpenRouter
   endpoints may log prompts — therefore never send personal data.
4. OpenRouter free limits (verify at deploy time): **20 requests/min**, **50 requests/day** for
   accounts with < $10 lifetime credits, **1000/day** with ≥ $10. The system must queue, throttle,
   retry with back-off, fall back across a configured model list, and degrade gracefully
   (deterministic analysis works without the LLM).

---

## 8. Internationalization
- UI languages: **English (`en`, default)**, **Russian (`ru`)**, **Kazakh (`kk`, Cyrillic)**.
- Each user picks their UI language. **During an exam the UI is forced to `Test.Language`.**
- Server returns error **codes** (`ProblemDetails.extensions.code`, e.g. `ATTEMPT_DEADLINE_PASSED`);
  the frontend translates them. Email/printable credential slips are generated in the selected language.
- Fonts must contain Kazakh letters: Ә ә Ғ ғ Қ қ Ң ң Ө ө Ұ ұ Ү ү Һ һ І і (use self-hosted Noto Sans or Inter, verified).

---

## 9. API conventions
- Base path `/api/v1`. JSON camelCase. Errors: RFC 9457 `application/problem+json` with
  `code`, `traceId`; **never** stack traces. Validation errors list field + code.
- Pagination: `?page=1&pageSize=25` (max 100) → `{ items, page, pageSize, totalCount }`.
- Concurrency: entities with `RowVersion` use `If-Match`/`rowVersion` field → 409 on conflict.
- Auth: HttpOnly cookies (`as_access`, `as_refresh`), CSRF via `X-XSRF-TOKEN` header (antiforgery).
- Endpoint map (summary — details in backend prompts):

```
Auth      POST /auth/login, /auth/mfa/verify, /auth/refresh, /auth/logout, /auth/change-password
          GET  /auth/me (user + college config: name, timeZone), /auth/csrf ; PATCH /auth/me/preferences
          POST /auth/mfa/setup, /auth/mfa/enable
Setup     GET /setup/status ; POST /setup/admin (only while no admin exists)
Admin     /admin/users (CRUD, bulk-import, reset-password, unlock, deactivate)
          /admin/groups, /admin/audit-log, /admin/modules/{id}/transfer, /admin/health
Teacher   /modules (CRUD) ; /modules/{id}/students (add/remove/add-group/sync-group)
          /modules/{id}/tests ; /tests/{id} (CRUD, publish, close, duplicate, preview)
          /tests/{id}/questions (CRUD, reorder, bulk-insert) ; /files (upload question image)
          /tests/{id}/attempts ; /attempts/{id} (detail) ; /attempts/{id}/restore
          /attempts/{id}/force-end ; /attempts/{id}/add-time ; /attempts/{id}/grade
          /attempts/{id}/integrity-verdict ; /tests/{id}/live ; /tests/{id}/add-time-all ; /tests/{id}/regrade
          /tests/{id}/statistics ; /modules/{id}/statistics ; /tests/{id}/export?format=xlsx|csv
          /ai/import (upload) ; /ai/jobs/{id} ; /ai/analysis/attempts/{id} ; /ai/analysis/tests/{id}
          /integrity-reports?testId= ; /integrity-reports/{id}
Student   /me/modules ; /me/tests ; /me/tests/{id} (pre-exam info)
          POST /me/tests/{id}/attempts (start/resume)
          GET  /me/attempts/{id}/state ; GET /me/attempts/{id}/questions/{position}
          PUT  /me/attempts/{id}/questions/{position}/answer
          POST /me/attempts/{id}/violations ; POST /me/attempts/{id}/beacon (sendBeacon)
          POST /me/attempts/{id}/submit ; GET /me/attempts/{id}/result
Internal  POST /internal/ai/callbacks   (HMAC-signed, AI service only, not routed publicly)
Hubs      /hubs/exam (student) ; /hubs/monitor (teacher)
```

---

## 10. Security baseline — 20 mandatory controls (server-side first)

| # | Control | Implementation in APEC Shield |
|---|---|---|
| 01 | **SQL Injection** | EF Core LINQ only; raw SQL only via `FromSqlInterpolated`/parameters; DB login least-privilege (no `db_owner`); AI service has no DB |
| 02 | **XSS** | React auto-escaping; rich text sanitized **server-side** (HtmlSanitizer allowlist) and client-side (DOMPurify) before any `dangerouslySetInnerHTML`; strict CSP (`default-src 'self'`, no inline scripts), `X-Content-Type-Options: nosniff` |
| 03 | **CSRF** | Cookies `SameSite=Strict` + ASP.NET Core antiforgery token in `X-XSRF-TOKEN` header on all state-changing requests; `sendBeacon` endpoint validates the exam token + Origin header |
| 04 | **File uploads** | allowlist extensions + **magic-byte** check; size limits (images 2 MB, AI import 10 MB); random stored names; storage outside web root; images re-encoded (strip EXIF/scripts); DOCX/XLSX zip-bomb limits; served with `Content-Disposition` and correct type; per-user quota |
| 05 | **SSRF** | server never fetches user-supplied URLs (images are uploaded, not linked); outbound HTTP only to configured AI service URL; AI service outbound only to `openrouter.ai`; callback URL fixed in config |
| 06 | **BOLA / IDOR** | every handler loads resources **scoped by owner** (teacher owns module; student assigned / owns attempt); integration tests try cross-user access on every endpoint |
| 07 | **Rate limiting** | ASP.NET Core `RateLimiter`: login 5/min per IP+username, MFA 5/min, API 120/min per user, answers 60/min per attempt, AI 10/min & daily quota per teacher; AI service also throttles |
| 08 | **Password hashing** | ASP.NET Core Identity `PasswordHasher` (PBKDF2-HMAC-SHA512, ≥ 600k iterations configured) or Argon2id; password policy ≥ 10 chars, breached/common-password list |
| 09 | **MFA** | TOTP (authenticator app) **required** for Admin and Teachers; recovery codes (hashed); optional for students |
| 10 | **Server-side permissions** | policy-based authorization on every endpoint, `[Authorize]` by default (fallback policy), resource-ownership services; UI checks are cosmetic |
| 11 | **RLS (Row Level Security)** | SQL Server RLS predicates on Modules/Tests/Questions/Attempts/AttemptQuestions/Violations using `SESSION_CONTEXT('UserId','Role')` set by an EF Core connection interceptor — defense in depth behind #06 |
| 12 | **JWT secret** | ≥ 256-bit random signing key from secret store/env (never in repo), HS256 or better, short-lived (10 min), validate issuer/audience/lifetime/alg; key rotation via `kid` |
| 13 | **API keys** | OpenRouter key and HMAC secrets only in env/secret store of the service that needs them; never in frontend, logs, or git; `.env.example` with placeholders; rotation procedure |
| 14 | **No localStorage tokens** | access/refresh tokens only in **HttpOnly, Secure, SameSite=Strict** cookies; nothing sensitive in localStorage/sessionStorage |
| 15 | **Default credentials** | no hardcoded admin; first-run bootstrap requires a one-time secret from env, forces password change + MFA enrollment; new users get random temp passwords with `MustChangePassword` |
| 16 | **CORS policy** | production = same origin, CORS disabled; dev allowlist exact origins only, `AllowCredentials` with no wildcard |
| 17 | **Webhook signatures** | AI→API callbacks signed HMAC-SHA256 over `timestamp.body`, 5-min window, constant-time compare, idempotency by job id; API→AI requests signed the same way |
| 18 | **Source maps** | `build.sourcemap = false` in production; CI fails if `*.map` is in the deploy artifact |
| 19 | **Clean production logs** | Serilog/structlog with redaction (passwords, tokens, cookies, answers, file contents, OpenRouter prompts); no PII; ProblemDetails without stack traces |
| 20 | **Dependencies** | lock files; `dotnet list package --vulnerable`, `npm audit`, `pip-audit` in CI; Dependabot; avoid packages with restrictive licenses (no MediatR/AutoMapper commercial versions) |

Additional: HTTPS + HSTS, security headers, account lockout (5 failures → 15 min), session
revocation on password change, audit log for all admin/teacher sensitive actions.

---

## 11. Repository layout (target)

```
APEC Shield/                         (git root — monorepo https://github.com/kanoDevX/apec-shield)
  PROJECT_SPEC.md, ENGINEERING_STANDARDS.md, README.md
  backend_implementation/  frontend_implementation/  ai_features_implementation/   (prompts)
  apec-shield-backend/               (.NET solution)
    apec-shield-backend.slnx
    Directory.Build.props  Directory.Packages.props  global.json  .editorconfig
    src/   ApecShield.Domain, ApecShield.Application, ApecShield.Infrastructure, ApecShield.Api
    tests/ ApecShield.UnitTests, ApecShield.IntegrationTests
  apec-shield-ai/                    (Python FastAPI service)
  apec-shield-frontend/              (Vite + React + TS + Tailwind v4)
  deploy/                            (docker-compose.yml, .env.example, sql/, observability/)
  docs/                              (SECURITY.md, OPERATIONS.md, adr/, …)
  .github/workflows/
```
**Path mapping for prompts:** wherever a prompt says `src/backend/…` read `apec-shield-backend/src/…`;
`src/frontend/…` → `apec-shield-frontend/…`; `src/ai-service/…` → `apec-shield-ai/…`;
`tests/…` (backend) → `apec-shield-backend/tests/…`. API dev URL: `https://localhost:7266`
(Vite proxy target). Dev database: SQL Server LocalDB `(localdb)\MSSQLLocalDB` (SQL Server 2025).

---

## 12. API ↔ AI service contract (shared by backend prompt 07 and all AI prompts)

### 12.1 Transport & authentication
- AI service base URL (private network): `http://ai-service:8000` (config `AiService:BaseUrl`).
- Every request **API → AI** and every callback **AI → API** is signed:
  ```
  X-AS-KeyId:     <key id>
  X-AS-Timestamp: <unix seconds>
  X-AS-Nonce:     <uuid v4>
  X-AS-Signature: v1=<hex(HMAC_SHA256(secret, "{timestamp}.{nonce}.{METHOD}.{path}.{hex(SHA256(raw body bytes))}"))>
  ```
  Receiver: reject if |now − timestamp| > 300 s, nonce seen in the last 10 min (replay cache),
  key id unknown, or signature mismatch (constant-time compare). Two **different** secrets:
  `AI_INBOUND_SECRET` (API→AI) and `API_CALLBACK_SECRET` (AI→API).
- Callback URL is fixed in AI service config (`API_CALLBACK_URL`), never taken from a request.

### 12.2 AI service endpoints
| Method & path | Body | Response |
|---|---|---|
| `POST /v1/jobs/question-import` | multipart: `meta` (JSON) + `file` | `202 {jobId}` |
| `POST /v1/jobs/attempt-analysis` | JSON | `202 {jobId}` |
| `POST /v1/jobs/cohort-analysis` | JSON | `202 {jobId}` |
| `GET /v1/jobs/{jobId}` | – | `{jobId, status, result?, error?}` (polling fallback) |
| `GET /health` | – | `{status, openrouter: "ok"|"degraded", queueDepth}` |

`jobId` is generated by the **API** (the `AiJob.Id`) and passed in `meta.jobId`/body `jobId`, so both sides share one id (idempotent: same jobId twice → same job).

### 12.3 Callback `POST {API}/api/v1/internal/ai/callbacks`
```json
{ "jobId": "guid", "type": "QuestionImport|AttemptAnalysis|CohortAnalysis",
  "status": "Completed|Failed", "result": { }, "error": { "code": "…", "message": "…" },
  "modelUsed": "provider/model:free | null", "durationMs": 1234 }
```

### 12.4 Question import
`meta`: `{ "jobId", "teacherLanguage": "en|ru|kk", "targetTestLanguage": "en|ru|kk",
"suggestAnswers": false, "defaultPoints": 1, "fileName": "sanitized.docx" }`

`result`:
```json
{ "detectedLanguage": "ru",
  "questions": [
    { "clientRef": "q1", "type": "SingleChoice", "text": "…", "points": 1, "difficulty": "Medium",
      "options": [ { "text": "…", "isCorrect": true } ],
      "answerKey": null,
      "explanation": null,
      "answerSource": "Marked|AiSuggested|Missing",
      "confidence": 0.93,
      "warnings": ["CORRECT_ANSWER_MISSING"],
      "sourcePage": 2 } ],
  "warnings": ["SCANNED_PDF_OCR_USED"],
  "stats": { "pages": 4, "characters": 15230, "questionsFound": 25, "chunks": 2 } }
```
`answerKey` follows the AnswerKeyJson shapes in §5 for non-choice types. `type` is one of the nine
types in §5. Warning codes: `CORRECT_ANSWER_MISSING`, `AMBIGUOUS_TYPE`, `OPTIONS_INCOMPLETE`,
`IMAGE_REFERENCED_NOT_IMPORTED`, `POSSIBLE_DUPLICATE`, `LOW_CONFIDENCE`, `TRUNCATED_INPUT`.

### 12.5 Attempt analysis (pseudonymized — no names, logins, IPs, free text)
Request:
```json
{ "jobId": "guid", "attemptRef": "a_<hmac>", "testRef": "t_<hmac>", "language": "en|ru|kk",
  "status": "Submitted|AutoSubmittedTimeout|TerminatedViolation|…",
  "durationLimitSeconds": 2400, "usedSeconds": 1810,
  "questions": [ { "questionRef": "q_<hmac>", "position": 1, "type": "SingleChoice",
      "difficulty": "Hard", "wordCount": 64, "optionCount": 4, "points": 2,
      "isCorrect": true, "pointsAwarded": 2, "totalTimeMs": 4200, "visitCount": 1,
      "answerChangeCount": 0, "firstViewedOffsetMs": 120000, "answeredOffsetMs": 124100 } ],
  "visits": [ { "questionRef": "q_…", "enteredOffsetMs": 120000, "leftOffsetMs": 124300 } ],
  "violations": [ { "type": "BriefFocusLoss", "offsetMs": 300000, "durationMs": 900, "action": "Logged" } ],
  "cohort": { "attemptsCount": 27,
    "perQuestion": [ { "questionRef": "q_…", "medianTimeMs": 38000, "p25TimeMs": 25000,
                       "p75TimeMs": 52000, "correctRate": 0.31 } ] } }
```
Result:
```json
{ "riskScore": 72, "riskLevel": "High",
  "signals": [ { "code": "FAST_CORRECT_HARD", "severity": "High", "weight": 25,
                 "questionRefs": ["q_…"], "evidence": { "timeMs": 4200, "cohortMedianMs": 38000 } } ],
  "summary": "Short explanation in the requested language.",
  "summarySource": "llm|template" }
```

### 12.6 Cohort analysis (collusion between students of one test)
Request: `{ jobId, testRef, language, attempts: [ { attemptRef, startedAtEpochMs,
answers: [ { questionRef, answerToken, isCorrect, answeredAtEpochMs } ] } ],
essays: [ { attemptRef, questionRef, text } ] }` — `answerToken` is an opaque hash of the
canonical answer (e.g. option id) so identical answers match without revealing content.
Essay texts are compared **locally** in the AI service and are **never sent to OpenRouter**.

Result: `{ pairs: [ { attemptRefA, attemptRefB, level: "Low|Medium|High",
sharedWrongAnswers, sharedWrongRate, answerSyncScore, essaySimilarity, evidence } ],
summary, summarySource }`.

### 12.7 Pseudonym mapping
The API derives refs with `HMAC_SHA256(PSEUDONYM_PEPPER, "<kind>:<guid>")` truncated to 16 hex
chars and stores the mapping inside the `AiJob` row, so results map back to real ids. The AI
service never receives real ids.

---

## 13. Extended features (Phase 2 — implemented by backend 10–14, frontend 09–11, AI 06–07)

Researched against Moodle Quiz, Canvas New Quizzes and commercial exam platforms. Each feature is
chosen for **anti-cheating value** or **teacher time savings** at a college.

| ID | Feature | Why it matters | Prompts |
|---|---|---|---|
| F01 | **Question Bank** — reusable questions per teacher, categories (tree) + tags, shared with co-teachers | Build once, reuse every semester | BE10, FE09 |
| F02 | **Random draw rules** — test = rules like "5 Easy from *Drilling*, 3 Hard from *HSE*" | Every student gets a different set → copying from neighbours is useless | BE10, FE09 |
| F03 | **Question versioning** — editing a bank question creates a new version; attempts keep the exact version they showed | Results never change silently; audit-proof | BE10 |
| F04 | **Interoperability** — import/export Moodle XML, GIFT, Aiken, QTI 2.1, plus APEC Shield JSON backup | Teachers bring existing Moodle banks; no lock-in | BE10, FE09 |
| F05 | **Calculated (parametric) questions** — new type `Calculated`: variables with ranges, formula, tolerance, unit; values generated per attempt | Each student gets different numbers in petroleum calculations (pressure, flow, porosity) → answers cannot be shared | BE11, FE09, AI06 |
| F06 | **Per-question time limit** (optional, Linear mode) | No time to look answers up | BE11, FE10 |
| F07 | **Exam Session (classroom mode)** — lobby, rotating 6-digit room PIN shown on the projector (changes every 30 s), "Start for everyone", late-join cutoff | Only students physically in the room can join; synchronised start | BE12, FE10 |
| F08 | **Network restriction** — test can only be taken from allowed IP ranges (e.g. "Computer lab 2", college network) | Blocks taking the exam from home with helpers | BE12, FE10/11 |
| F09 | **Accommodations & overrides** — per-student/group extra time (minutes or ×1.5), other window, extra attempts; standing accommodation profile | Fairness for students with special needs; handles sick students | BE12, FE10 |
| F10 | **Test kinds** — `Exam` (full lockdown), `Quiz` (lockdown, lighter), `Practice` (no lockdown, instant feedback, unlimited attempts, not graded) | Students train before the real exam | BE12, FE10 |
| F11 | **Gradebook** — module grade = weighted tests; Kazakhstan credit grading scale (letter + GPA + traditional 5-point), configurable by Admin | Ready grades for the college journal | BE13, FE11 |
| F12 | **Official documents (PDF)** — exam record sheet (экзаменационная ведомость / емтихан ведомосы), student result sheet, **violation incident report** with evidence timeline | Paper trail for the college and disciplinary commission | BE13, FE11 |
| F13 | **Appeals** — student disputes a question within N days; teacher accepts (regrade) or rejects with reply | Transparent, fewer conflicts | BE13, FE11 |
| F14 | **Academic structure** — academic years & semesters; modules belong to a semester; end-of-semester archive | Order across years | BE13, FE11 |
| F15 | **Co-teachers** — module collaborators with role Editor / Grader / Viewer | Several teachers per subject | BE13, FE11 |
| F16 | **Notifications** — in-app notification centre (real-time), optional email (SMTP); events: test opened, violation, restore, appeal, AI job done, grade published | Nobody misses anything | BE14, FE11 |
| F17 | **System settings & feature flags** (Admin) — college name/logo, time zone, grading scale, networks, retention, AI on/off & quotas | Configurable without redeploy | BE14, FE11 |
| F18 | **Observability** — OpenTelemetry traces/metrics/logs, dashboards, alerts (e.g. spike of `TerminatedConnectionLost` = network problem in a lab) | Operated like a commercial product | BE14 |
| F19 | **Compliance (Kazakhstan Personal Data Law No. 94-V)** — personal data stored on servers in Kazakhstan, privacy notice/consent on first login, retention policy, data export/erasure on request by Admin | Legal requirement | BE14, FE11 |
| F20 | **Exam accessibility options** — font size, high contrast, line spacing inside the lockdown page | Inclusive without weakening lockdown | FE10 |
| F21 | **AI question generation** from lecture material (teacher uploads PDF/DOCX → draft questions with source citations), distractor generation, calculated-question variants | Saves hours of test writing | AI06, FE09 |
| F22 | **AI translation** of a test between en / ru / kk (draft, teacher confirms) | One test for all language groups | AI06, FE09 |
| F23 | **AI quality review** of a test (ambiguous wording, several correct answers, answer leaked in another question, difficulty balance) + plain-language explanation of item analysis | Better questions → fairer results | AI07, FE09 |
| F24 | **AI essay grading assistant** (opt-in by Admin, off by default) — rubric-based suggested score + justification; teacher always confirms | Faster grading of open questions | AI07, FE11 |

### 13.1 Data-model additions
`QuestionBankCategory (Id, OwnerTeacherId, ParentId?, Name, Path)`, `BankQuestion (Id, CategoryId,
CurrentVersionId, Tags[], IsArchived)`, `BankQuestionVersion (Id, BankQuestionId, VersionNo, Type,
Text, AnswerKeyJson, OptionsJson, Points, Difficulty, CreatedAt, CreatedBy)` (immutable),
`TestDrawRule (Id, TestId, CategoryId, IncludeSubcategories, Difficulty?, Tags?, Count,
PointsEach?)`, `CalculatedDefinition` (inside AnswerKeyJson: variables [{name, min, max, step,
decimals}], formula, tolerance (absolute|relative), unit, sharedVariableGroup?),
`AttemptQuestion.VariablesJson` (values generated for this attempt) and `.QuestionVersionId`,
`Question.TimeLimitSeconds?`, `Test.Kind (Exam|Quiz|Practice)`, `Test.AllowedNetworkIds[]`,
`NamedNetwork (Id, Name, Cidrs[])`, `ExamSession (Id, TestId, TeacherId, Room, Status
(Lobby|Running|Closed), PinSecret, StartedAt, LateJoinCutoffMinutes)`, `ExamSessionParticipant`,
`StudentAccommodation (StudentId, TimeMultiplier?, ExtraMinutes?, Note)`, `TestOverride (TestId,
StudentId?|GroupId?, AvailableFrom?, AvailableUntil?, DurationMinutes?, ExtraAttempts?, Reason)`,
`AcademicYear`, `Semester (Id, AcademicYearId, Name, StartsOn, EndsOn)`, `Module.SemesterId`,
`ModuleCollaborator (ModuleId, TeacherId, Role Editor|Grader|Viewer)`, `GradingScale (Id, Name,
BandsJson, IsDefault)`, `GradebookItem (ModuleId, TestId, Weight, Aggregation Best|Last|Average)`,
`Appeal (Id, AttemptId, QuestionId, StudentId, Text, Status Open|Accepted|Rejected, Reply,
ResolvedBy, CreatedAt, ResolvedAt)`, `Notification (Id, UserId, Type, PayloadJson, ReadAt,
CreatedAt)`, `SystemSetting (Key, ValueJson, UpdatedBy, UpdatedAt)`, `FeatureFlag (Key, Enabled,
Description)`, `DataRequest (Id, SubjectUserId, Kind Export|Erase, Status, RequestedBy, CompletedAt)`,
`ConsentRecord (UserId, PolicyVersion, AcceptedAt)`.

### 13.2 Default Kazakhstan credit grading scale (Admin can edit)
| % | Letter | GPA | Traditional |
|---|---|---|---|
| 95–100 | A | 4.00 | Excellent (5) |
| 90–94 | A− | 3.67 | Excellent (5) |
| 85–89 | B+ | 3.33 | Good (4) |
| 80–84 | B | 3.00 | Good (4) |
| 75–79 | B− | 2.67 | Good (4) |
| 70–74 | C+ | 2.33 | Satisfactory (3) |
| 65–69 | C | 2.00 | Satisfactory (3) |
| 60–64 | C− | 1.67 | Satisfactory (3) |
| 55–59 | D+ | 1.33 | Satisfactory (3) |
| 50–54 | D | 1.00 | Satisfactory (3) |
| 0–49 | F | 0.00 | Unsatisfactory (2) |

### 13.3 Additional AI endpoints (extends §12; same HMAC, job & callback rules)
| Path | Purpose | Result |
|---|---|---|
| `POST /v1/jobs/question-generation` | multipart: `meta {jobId, language, count, types[], difficultyMix, topicHint?}` + source file | same shape as §12.4 plus `sourceQuote` per question |
| `POST /v1/jobs/translation` | `{jobId, sourceLanguage, targetLanguage, questions[]}` (no student data) | translated questions, same refs, `warnings` |
| `POST /v1/jobs/quality-review` | `{jobId, language, questions[], itemStats?[]}` | `{issues:[{questionRef, code, severity, message, suggestion}], summary}` |
| `POST /v1/jobs/essay-assist` | `{jobId, language, question, rubric, maxPoints, essays:[{essayRef, text}]}` — only when Admin flag `AiEssayAssist` is on; text is PII-scrubbed by the API first | `{suggestions:[{essayRef, points, justification, rubricMatches[]}]}` |
| `POST /v1/jobs/calculated-variants` | `{jobId, language, sourceQuestion}` | proposed `Calculated` definition (variables, formula, unit) |

---

## 14. Legal, privacy & UX compliance checklist — 20 items (implemented by backend 16, frontend 12)

Applies to a **free, non-commercial college platform** that may hold data of **minors** (college
students can be 15–17). Kazakhstan Personal Data Law No. 94-V applies (see §13 F19). Items that do
not fit the product are kept, marked **N/A**, with the rule that keeps them N/A.

| # | Item | Implementation in APEC Shield |
|---|---|---|
| 01 | **Privacy policy** | Public page `/privacy` in en/ru/kk, versioned (`LegalDocument` Kind=Privacy), linked from login page and footer. Content: controller (college), purposes (assessment), data list (§14 #07), legal basis, retention (§13 F19), processors (hosting, OpenRouter — pseudonymised data only), rights & how to use them (#20), contact of the person responsible for personal data. |
| 02 | **Terms of service** | Page `/terms`, versioned; includes **academic integrity rules** (what ends a test, how restore/appeal works) and acceptable use. Acceptance required at first login and on new version (`ConsentRecord`, Kind=Terms). |
| 03 | **Refund policy** | **N/A — the platform is free; there are no payments.** ToS states "free of charge". Rule: if any paid feature is ever added, a refund policy becomes mandatory before release. |
| 04 | **Cookie policy** | Page `/cookies` listing **every** cookie & storage key with purpose, duration, type: `as_access`, `as_refresh`, `as_mfa`, `as_exam`, `as_csrf_c`, `XSRF-TOKEN` (all strictly necessary), localStorage `theme`, `lang`, `cookieNotice` (preferences). Generated from a single registry in code so the page never drifts. |
| 05 | **Cookie consent banner** | Only strictly necessary cookies are used → a **non-blocking information notice** ("We use only necessary cookies — details") shown once. **No analytics/marketing cookies or trackers.** Rule: adding any non-essential cookie requires an opt-in banner with equally prominent Accept/Reject before release. |
| 06 | **Check form consents** | No pre-ticked boxes anywhere. Each form that collects personal data shows a short purpose note + privacy link. Exam rules checkbox unticked by default. Bulk import requires Admin to confirm "the college has a legal basis / consents for these students". Consents stored with version and timestamp. |
| 07 | **No unnecessary data** | Data minimisation: only FullName, login, group, preferred language, optional email, accommodation flag. **Never** collect birth date, IIN, phone, address, photo, webcam, location. IPs stored as keyed hash, User-Agent truncated. `docs/DATA_INVENTORY.md` (record of processing) lists every field, purpose, retention — PR checklist requires updating it for any new personal field. |
| 08 | **Audit third-party SDKs** | No third-party scripts, CDNs, analytics, fonts or embeds in the SPA (CSP enforces `'self'`). Generate SBOMs (CycloneDX) for .NET, npm and Python in CI; licence + vulnerability review; `docs/SUBPROCESSORS.md` lists external services (OpenRouter + model providers) with what data they receive. |
| 09 | **Remove dark patterns** | Equal visual weight for "Cancel/Reject" and "Confirm/Accept"; no confirmshaming text; no fake urgency; destructive actions clearly labelled; exam warnings factual. UX copy review checklist in `docs/UX_COPY_RULES.md`. |
| 10 | **Remove hidden fees** | **N/A — no fees.** AI quotas for teachers are shown transparently (remaining requests, reset time); nothing is charged. |
| 11 | **Remove fake reviews** | **N/A — no reviews or testimonials.** Rule: the login/landing page shows no testimonials, ratings or invented statistics; only real, computed numbers may be displayed. |
| 12 | **Remove unsupported claims** | Forbidden in UI/docs: "100 % cheat-proof", "AI detects cheating", "impossible to cheat". Allowed: "detects leaving the test page", "AI gives hints for review, not proof". Banned-phrase lint over locale files in CI. |
| 13 | **Accessibility alt text** | `ImageAltText` **required** when a question has an image (validation in backend & builder); logo/icons have accessible names; decorative images `alt=""`. |
| 14 | **Fix color contrast** | WCAG 2.1 AA: text ≥ 4.5:1, large text & UI components ≥ 3:1, in light, dark and high-contrast themes; automated token contrast test + axe in Playwright. Status never conveyed by colour alone. |
| 15 | **Keyboard navigation** | Every flow usable without a mouse (incl. exam, builder drag-and-drop via keyboard sensor); visible focus ring; "Skip to content" link; logical tab order; no keyboard traps except the modal focus trap with Esc. |
| 16 | **Add business details** | Footer + `/about` page: college legal name, address, BIN, contact email/phone, responsible person for personal data, support contact — **configured by Admin in settings (§13 F17), never hard-coded or invented.** |
| 17 | **Age consent for kids' data** | Students can be minors. `StudentProfile.IsMinor` (set by Admin at creation/import — **no birth date stored**) + `GuardianConsent (StudentId, ConsentOnFile bool, DocumentRef, RecordedBy, RecordedAt)` confirming the college holds the signed consent of a parent/legal representative. Until recorded, the account is created but **login is blocked** with a clear message (`GUARDIAN_CONSENT_REQUIRED`); Admin dashboard lists missing consents. Age threshold and form wording to be confirmed with the college lawyer. |
| 18 | **Unsubscribe link in emails** | Every non-essential email (notifications, digests) has a one-click unsubscribe link (signed, expiring token) + `List-Unsubscribe` / `List-Unsubscribe-Post` headers (RFC 8058). Security/transactional emails (password reset, account created) are exempt but include a "manage notifications" link. |
| 19 | **License fonts/images** | Only licensed assets: Noto Sans (SIL OFL), Lucide icons (ISC), own logo. `THIRD_PARTY_NOTICES.md` generated from SBOM; CI licence allowlist (MIT, Apache-2.0, BSD, ISC, OFL, MPL-2.0); AGPL/GPL dependencies need explicit approval. Teachers confirm on upload that they have the right to use the image. |
| 20 | **Data deletion request** | Self-service in profile: "Request my data" / "Request deletion" → `DataRequest` (§13 F19) → Admin processes within a stated deadline; user is notified. The response explains what must be kept (official grades/records required by the college) and anonymises everything else. |
