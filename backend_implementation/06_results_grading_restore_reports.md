# Backend Prompt 06 — Grading, Results, Access Restoration, Live Monitoring, Statistics & Export

## Role
Senior .NET engineer. Attach `PROJECT_SPEC.md` (§4, §5, §6.4, §7) and code from prompts 01–05.

## Task

### 1. Grading service (`IGradingService`, pure & unit-tested)
- Implements scoring rules for all types in spec §5. Normalisation for text answers: trim,
  Unicode NFC, case-fold (culture-invariant), collapse whitespace, optional "ignore punctuation".
  Kazakh/Russian letters must compare correctly (е/ё option configurable).
- Numeric: parse with invariant culture, accept both `,` and `.` as decimal separator; `|answer −
  value| ≤ tolerance`.
- Essays → `GradingStatus = PendingManual`; attempt `Percent` is provisional until graded.
- Score, MaxScore, Percent (2 decimals), Passed (≥ PassingPercent). Re-grading is possible after a
  teacher edits an answer key **only** via an explicit `POST /tests/{id}/regrade` (audited).

### 2. Teacher result views (owner teacher only; 404 otherwise)
- `GET /tests/{id}/attempts` → one row per assigned student (also those without attempts):
  student, group, status, started, submitted, duration used, score/percent, violations count,
  last violation type, risk level (from IntegrityReport), restore count. Filters: status, group,
  risk, "flagged only". Sort by any column. Paginated.
- `GET /attempts/{id}` → full detail: per question (position, type, text, student answer rendered,
  correct answer, points, `TotalTimeMs`, visit count, answer change count, first viewed),
  **visit timeline** (QuestionVisits), **violation timeline**, access restorations, integrity
  report, client info (UA; IP shown only as hash).
- `POST /attempts/{id}/grade {items:[{questionId, points, comment}]}` → manual essay grading,
  points 0..max, recompute totals, `GradingStatus=Graded`.
- `PUT /attempts/{id}/integrity-verdict {verdict: Cleared|Confirmed, note}`.

### 3. Access restoration (the "error happened, let the student continue" feature)
`POST /attempts/{id}/restore {mode: ResumeSameAttempt|GrantNewAttempt, extraMinutes 0–120, reason (10–500 chars)}`
- Allowed only from `TerminatedViolation`, `TerminatedConnectionLost`, `TerminatedByTeacher`
  (and `AutoSubmittedTimeout` for `GrantNewAttempt` only).
- `ResumeSameAttempt`: status → `ResumeAllowed`; the student continues with the same questions and
  answers; remaining time = `RemainingSecondsAtEnd + extraMinutes` (min 60 s); the test window
  (`AvailableUntil`) is ignored for this resume, documented.
- `GrantNewAttempt`: old attempt → `Voided` (kept for history, excluded from best score);
  student gets one extra allowed attempt for this test (store `ExtraAttemptsGranted` on a
  `TestStudentOverride` row).
- Writes `AccessRestoration` + `AuditLog`, notifies the student (in-app notification flag) and
  the monitor hub. `RestoreCount` incremented. Restoring more than 3 times shows a warning flag.

### 4. Teacher live controls
- `POST /attempts/{id}/force-end {reason}` → `TerminatedByTeacher`, hub `AttemptTerminated`.
- `POST /attempts/{id}/add-time {minutes 1–120, reason}` → extends `DeadlineAt`, hub `TimeAdjusted`.
- `POST /tests/{id}/add-time-all {minutes, reason}` → for all `InProgress` attempts (e.g. power outage).

### 5. SignalR hub `/hubs/monitor` (Teacher + MFA; join only own tests)
- `JoinTest(testId)` with ownership check. Server pushes: `AttemptStarted`, `Progress
  {attemptId, answeredCount, currentPosition}` (throttled to 1/5 s per attempt), `Violation
  {attemptId, type, action}`, `AttemptEnded {attemptId, status}`, `HeartbeatState {attemptId,
  online}`.
- Initial snapshot `GET /tests/{id}/live` → all assigned students with live state.

### 6. Statistics (`GET /tests/{id}/statistics`)
- Score distribution (histogram buckets of 10%), mean, median, std dev, min/max, pass rate,
  average duration, completion vs. terminated counts.
- **Item analysis per question:** difficulty index *p* (share correct), discrimination index
  (upper 27% minus lower 27%, and point-biserial correlation), average/median time, option
  selection frequency (distractor analysis), most common wrong answer. Flag questions with
  p < 0.2, p > 0.95 or discrimination < 0.1 as "review question".
- Module-level summary `GET /modules/{id}/statistics` across tests.

### 7. Export
- `GET /tests/{id}/export?format=xlsx|csv&lang=en|ru|kk` → ClosedXML workbook: sheet "Results"
  (one row per student), sheet "Questions" (item analysis), sheet "Violations".
  Column headers localised. **CSV injection protection:** prefix cells starting with `=`, `+`,
  `-`, `@`, tab, CR with `'`. Stream the file; file name `APEC-Shield_{TestTitle}_{date}.xlsx`
  sanitised.

### 8. Student results
- `GET /me/attempts/{id}/result` respects `ResultVisibility`:
  `Hidden` → status only; `ScoreOnly` → score/percent/passed; `ScoreAndReview` → per-question
  correctness and correct answers **only after the test is Closed or AvailableUntil passed**
  (prevents leaking answers to classmates still writing).
- Terminated attempts show "Ended due to rule violation — contact your teacher" (localised code).

## Acceptance criteria
- Grading unit tests for each question type including partial credit and Kazakh text normalisation.
- Restore(Resume) lets the student continue with preserved answers and correct remaining time
  (integration test with `FakeTimeProvider`).
- Teacher cannot restore/force-end/grade attempts of another teacher's test (404).
- Excel export opens in Excel/LibreOffice; a name like `=HYPERLINK(...)` is neutralised.
- `ScoreAndReview` does not reveal answers while the test window is open.
