# Backend Prompt 04 — Modules, Student Access Lists, Tests, Questions & Image Uploads

## Role
Senior .NET engineer. Attach `PROJECT_SPEC.md` (§3, §4, §5, §6.1, §10 #02 #04 #05 #06) and code
from prompts 01–03.

## Task
Teacher-facing content management. Every endpoint: policy `TeacherOnly` + MFA, and **ownership
enforced in the application service** (load by `Id AND OwnerTeacherId = currentUser`); a missing or
foreign resource returns **404** (not 403) to avoid revealing existence.

### 1. Modules (`/api/v1/modules`)
- CRUD: `SubjectName` (required), `Code` (e.g. "PET-201", unique per teacher), `Description`.
  Archive instead of delete when tests/attempts exist; hard delete only if empty.
- List with counts: tests, assigned students, active attempts.
- Access list:
  - `GET /modules/{id}/students` (paginated, search)
  - `POST /modules/{id}/students {studentIds[]}` — only active Student accounts
  - `POST /modules/{id}/students/add-group {groupId}` — inserts current group members (snapshot,
    `SourceGroupId` set)
  - `POST /modules/{id}/students/sync-group {groupId}` — adds new members, optionally removes
    students who left the group (flag), returns a diff
  - `DELETE /modules/{id}/students/{studentId}` — blocked with `STUDENT_HAS_ACTIVE_ATTEMPT` if an
    attempt is in progress
- `GET /students/lookup?search=` and `GET /groups` (read-only) for teachers to pick students.

### 2. Tests (`/api/v1/modules/{moduleId}/tests`, `/api/v1/tests/{id}`)
- Create/update all settings from spec §4 and §6.1 with safe defaults (Language=`en`,
  MaxAttempts=1, ShuffleQuestions=true, ShuffleOptions=true, NavigationMode=Free,
  ResultVisibility=ScoreOnly, ViolationMode=TerminateImmediately, BlurToleranceMs=1500,
  RequireFullscreen=true, BlockClipboard=true, HeartbeatTimeoutSeconds=20).
- `AccessCode` optional: stored as hash, compared in constant time, rate-limited.
- `POST /tests/{id}/publish` — runs all domain validations, returns a list of problems if invalid
  (`TEST_NOT_PUBLISHABLE` + details per question).
- `POST /tests/{id}/close` (no new attempts; running attempts continue until deadline),
  `POST /tests/{id}/reopen`, `POST /tests/{id}/archive`.
- `POST /tests/{id}/duplicate {targetModuleId?}` — deep copy (questions, options, images) as Draft.
- `GET /tests/{id}/preview` — teacher preview with answer keys; never creates an Attempt.
- Optimistic concurrency with `rowVersion` → 409 `CONCURRENCY_CONFLICT`.
- Editing questions or anti-cheat-relevant settings is blocked once any attempt exists
  (`TEST_LOCKED_HAS_ATTEMPTS`); availability window, duration extension and closing remain editable.

### 3. Questions (`/api/v1/tests/{testId}/questions`)
- CRUD for all 9 types from spec §5 with type-specific FluentValidation validators:
  - choice types: 2–10 options, option text 1–1000 chars, SingleChoice exactly 1 correct,
    MultipleChoice ≥ 1 correct, TrueFalse auto-creates 2 options in the test language
  - ShortAnswer: 1–20 accepted answers; Numeric: finite value, tolerance ≥ 0
  - FillInTheBlanks: every `[[id]]` in text has a key and vice versa
  - Matching: 2–10 pairs, unique left values; Ordering: 2–10 items; Essay: maxWords 10–2000
  - Points 0.5–100 (step 0.5); Difficulty required (default Medium)
- `PUT /tests/{testId}/questions/reorder {questionIds[]}`
- `POST /tests/{testId}/questions/bulk {questions[]}` — used by the AI import "Insert" action;
  validates every item, all-or-nothing transaction, returns per-item errors; marks `Source=AiImport`.
- **Rich text:** question/option text accepts a limited HTML subset (p, br, b, strong, i, em, u,
  sub, sup, ul, ol, li, code, pre, table, thead, tbody, tr, th, td, span with class `math`).
  Sanitize on write with `HtmlSanitizer` (allowlist tags/attributes, no `style`, no `on*`, no
  `javascript:`/`data:` URLs, no `img` tags — images only via `ImageFileId`). Store the sanitized
  output. Unit-test against an XSS payload corpus (OWASP cheat-sheet vectors).
- Response DTOs for teachers include answer keys; **DTOs used by student endpoints must be separate
  types** without `IsCorrect`/`AnswerKey` (enforced by a unit test that reflects over student DTOs).

### 4. Question images (`POST /api/v1/files/question-images`, multipart)
- Max 2 MB, allowed: PNG, JPEG, WEBP. Check extension **and magic bytes**; reject SVG, GIF
  (animated), HTML, anything else.
- Decode and **re-encode** the image with a safe library (e.g. `SixLabors.ImageSharp` — check
  license — or `SkiaSharp`), strip metadata/EXIF, limit dimensions to 4096×4096, refuse
  decompression bombs (pixel count limit).
- Store under `FileStorage:RootPath/{yyyy}/{MM}/{randomGuid}.{ext}` — outside `wwwroot`; DB keeps
  `StoredFile` with SHA-256; original file name sanitized (only for display).
- Serve via `GET /api/v1/files/{id}` with authorization: owner teacher, or a student who has an
  active/finished attempt containing that question. Headers: correct `Content-Type`,
  `X-Content-Type-Options: nosniff`, `Content-Disposition: inline; filename="image.png"`,
  `Cache-Control: private`.
- Per-teacher storage quota (default 500 MB). No URL-based image import anywhere (**SSRF**).

## Deliverables
Endpoints, services, validators, sanitizer configuration, file storage service (`IFileStorage`
abstraction with local-disk implementation), tests.

## Acceptance criteria
- Teacher B gets 404 for every endpoint using Teacher A's module/test/question/file IDs
  (integration tests for each route).
- `<img src=x onerror=alert(1)>` and `<a href="javascript:…">` are removed on save.
- Uploading a renamed `.exe` as `.png` → 400 `FILE_TYPE_NOT_ALLOWED`.
- Publishing an invalid test returns a precise problem list.
- Student DTO reflection test passes (no answer-key properties).
