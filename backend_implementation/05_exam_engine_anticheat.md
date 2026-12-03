# Backend Prompt 05 — Exam Engine, Server-Side Timing & Anti-Cheat (CORE)

## Role
Senior .NET engineer specialised in real-time systems and exam integrity. Attach
`PROJECT_SPEC.md` (**all of §6**, §8, §9) and code from prompts 01–04. This is the most important
part of APEC Shield: **the server is the single authority** for time, state and violations.
Assume the browser can be manipulated.

## Task

### 1. Student test listing
- `GET /api/v1/me/modules` and `GET /api/v1/me/tests` — only modules where the student is in
  `ModuleStudent`, tests `Published`/`Closed`. Each test shows a computed state:
  `Upcoming` (before AvailableFrom), `Available`, `InProgress`, `ResumeAllowed`, `Completed`,
  `Terminated` (awaiting teacher), `Missed` (window passed, no attempt), with attempts used/allowed.
- `GET /api/v1/me/tests/{id}` — pre-exam info: title, instructions, language, duration,
  question count, rules (which actions end the test, from anti-cheat settings), `requiresAccessCode`.

### 2. Start / resume — `POST /api/v1/me/tests/{testId}/attempts {accessCode?, clientInfo}`
Inside a **serializable transaction** (or app lock `sp_getapplock` on `testId:studentId`):
1. Validate all rules in spec §6.3.1. Errors: `TEST_NOT_AVAILABLE`, `NOT_ASSIGNED` (return 404),
   `NO_ATTEMPTS_LEFT`, `ACCESS_CODE_INVALID` (rate-limited 5/10 min), `ATTEMPT_ALREADY_ACTIVE`.
2. If an attempt is `ResumeAllowed` → resume it: new session token, `DeadlineAt = now +
   RemainingSecondsAtEnd + ExtraMinutes`, status `InProgress`.
   If an attempt is `InProgress` and the student calls start again (e.g. second tab) →
   **do not** return a new session; record `MultipleSessions` and apply the violation policy.
3. Otherwise create the Attempt: select questions (random subset if `QuestionsPerAttempt`), shuffle
   order and options with a **cryptographically secure RNG** (`RandomNumberGenerator`), persist
   `AttemptQuestion` rows with `Position` and `OptionOrderJson`.
4. `DeadlineAt = min(now + Duration, AvailableUntil)`.
5. Generate the exam session token (32 random bytes, base64url), store SHA-256 hash, set cookie
   `as_exam` (HttpOnly, Secure, SameSite=Strict, **Path=/** so both `/api/v1/me/attempts/*` and
   `/hubs/exam` receive it, expires at DeadlineAt + 5 min). The cookie value is
   `{attemptId}.{token}`; the server looks up the attempt by id and compares the token hash in
   constant time. Only one exam cookie exists at a time (a student has at most one active attempt).
6. Store `StartIpHash` (HMAC-SHA256 of IP with server pepper), `StartUserAgent` (truncated 256).
7. Return `{attemptId, deadlineAt, serverNow, questionCount, navigationMode, antiCheat settings, language, watermarkText}`.
   `watermarkText` = `"{FullName} · {UserName}"`.

### 3. Exam endpoints (all require: Student owns attempt, valid `as_exam` token, status `InProgress`, now ≤ DeadlineAt + 5 s)
- `GET /me/attempts/{id}/state` → status, serverNow, deadlineAt, answered positions, current
  position, warnings used. Used after reconnect (if allowed) and for the progress grid.
- `GET /me/attempts/{id}/questions/{position}` → student DTO (text, image URL, options in the
  attempt's shuffled order with **opaque per-attempt option ids**, matching right side shuffled,
  saved answer). **Never** include correctness or keys.
  Side effect — **timing**: close the currently open `QuestionVisit` (LeftAt = now) and open a new
  one for this question (EnteredAt = now); increment `VisitCount`; set `FirstViewedAt` once.
  In `Linear` navigation mode: allow only `position == current` or `current + 1` after answering;
  no going back (`NAVIGATION_NOT_ALLOWED`).
- `PUT /me/attempts/{id}/questions/{position}/answer {answer, clientSentAt}` → validate answer
  shape against question type; store `AnswerJson`, `AnsweredAt = server now`,
  increment `AnswerChangeCount` if changed; idempotent for identical payloads; rate-limit 60/min.
  After deadline → 409 `ATTEMPT_DEADLINE_PASSED`.
- `POST /me/attempts/{id}/submit` → close open visit, compute per-question `TotalTimeMs`, grade
  (prompt 06 grading service), status `Submitted`, clear `as_exam` cookie, enqueue AI attempt analysis.
- `POST /me/attempts/{id}/violations {type, clientTimestamp, durationMs?, details?}` → see §5.
- `POST /me/attempts/{id}/beacon` — for `navigator.sendBeacon` on `pagehide`. Accepts
  `text/plain` JSON body (sendBeacon cannot set custom headers, so CSRF header is not available):
  validate `as_exam` cookie + `Origin`/`Sec-Fetch-Site: same-origin` header + body attempt id;
  record `PageUnload` and apply policy. Exempt only this route from antiforgery, document why.

### 4. SignalR hub `/hubs/exam` (authorize: Student; validate exam token on connect)
- `OnConnectedAsync`: attempt id from query, verify ownership + token + `InProgress`.
  Maintain a connection registry (`IExamConnectionRegistry`, in-memory `ConcurrentDictionary`;
  interface ready for Redis backplane). If another connection for this attempt exists →
  record `MultipleSessions` for both, apply policy, abort the older connection.
- Client → server `Heartbeat({visible, focused, fullscreen, position, clientTime})` every 5 s.
  Server stores `LastHeartbeatAt` (in memory + persisted every 30 s), and cross-checks:
  `visible=false` or `fullscreen=false` (when required) in a heartbeat without a matching
  violation report → `ClientTampering`/corresponding violation.
- Client → server `ReportViolation(...)` (same as REST, lower latency).
- Server → client `AttemptTerminated({reason, code})`, `TimeAdjusted({deadlineAt})`,
  `Warning({type, warningsLeft})`, `ForceSubmit()`.
- `OnDisconnectedAsync`: start a grace timer (= `HeartbeatTimeoutSeconds`).

### 5. Violation policy service (`IViolationPolicy`)
- Persist every event as `ViolationEvent` with server timestamp (client timestamp kept only as info).
- `WindowBlur` with `durationMs < BlurToleranceMs` → store as `BriefFocusLoss`, log-only.
  (Client reports blur end with duration; if focus never returns, the hidden/heartbeat path applies.)
- Terminating types (spec §6.2) with `TerminateImmediately` → `Attempt.TerminateForViolation(type)`:
  close open visit, save `RemainingSecondsAtEnd`, grade what was answered, set flag, push
  `AttemptTerminated` via hub, notify teacher monitor hub, write AuditLog, enqueue AI analysis.
- `WarnThenTerminate` → increment `WarningCount`, push `Warning`; terminate when
  `WarningCount > MaxWarnings`.
- Log-only types never terminate; more than 20 log-only events/minute → rate-limited & summarised.
- Idempotent: duplicate events for an already-terminated attempt are stored but do nothing else.
- Unknown `type` → 400. `details` limited to 1 KB, stripped of HTML.

### 6. Background services (`IHostedService`, use `PeriodicTimer`, `TimeProvider`)
- `HeartbeatWatchdog` (every 5 s): `InProgress` attempts with `LastHeartbeatAt` older than
  `HeartbeatTimeoutSeconds` → `TerminateConnectionLost` (status distinct from cheating, spec §6.4).
  Skip attempts that started < 15 s ago (connection setup).
- `DeadlineEnforcer` (every 5 s): `InProgress` with `DeadlineAt + 5 s < now` → `AutoSubmit`.
- Both are idempotent and safe with multiple app instances (use `UPDATE … WHERE Status='InProgress'`
  with rowversion / `OUTPUT` to claim work).

### 7. Server-side suspicious-activity signals (stored as log-only events for AI analysis)
- `AnswerTooFast`: answer saved < 1 s after the question was served while the question has > 30 words.
- `UnservedQuestionAnswer`: answer for a position not currently open (skipping the view endpoint).
- `NetworkChanged`: IP or User-Agent change during an attempt (log-only — mobile networks change).
- `ClockDrift`: `clientSentAt` differs from server time by > 2 min.

### 8. Time synchronisation
- Every exam response includes header `X-Server-Time` (ISO-8601). Client computes offset;
  the remaining time is always `deadlineAt − (Date.now() + offset)`.

## Deliverables
Application services (`ExamService`, `ViolationPolicy`, `AttemptTimingService`), endpoints, hub,
connection registry, hosted services, tests.

## Acceptance criteria (automated tests required)
- Two concurrent start requests create exactly one attempt.
- Answer after deadline → 409; auto-submit happens ≤ 10 s after deadline.
- Opening a second hub connection terminates the attempt with `MultipleSessions`.
- Stopping heartbeats for 20 s → `TerminatedConnectionLost`.
- `WindowBlur` 800 ms (tolerance 1500) → log-only; `TabHidden` → terminated immediately.
- Student payloads never contain correctness data (JSON snapshot test).
- Per-question `TotalTimeMs` equals sum of visits within ±50 ms in a simulated timeline using `FakeTimeProvider`.
- Student A cannot read, answer, or report violations on Student B's attempt (404).
