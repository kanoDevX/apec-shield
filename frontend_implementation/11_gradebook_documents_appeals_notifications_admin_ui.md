# Frontend Prompt 11 — Gradebook, PDF Documents, Appeals, Notifications, Co-Teachers & Admin Settings

## Role
Senior frontend engineer. Attach `PROJECT_SPEC.md` (**§13 F11–F19, F24**), `ENGINEERING_STANDARDS.md`,
and code from frontend prompts 01–10. Backend: prompts 13–15.

## Task

### 1. Gradebook `/teacher/modules/:id/gradebook`
- Spreadsheet-like grid (virtualised rows, sticky first column/header): students × gradebook items,
  cells show % + letter with status icons (violation ⚠, terminated, adjusted ✎, not published 🔒);
  final columns weighted %, letter, GPA, traditional grade.
- Item settings popover: weight, aggregation (Best/Last/Average); weights sum indicator.
- Cell click → attempt detail; manual adjustment dialog (value + comment, shows audit trail).
- "Publish grades" per item (confirm: "Students will see their results and get a notification").
- Export XLSX; print view.
- Student `/student/grades`: per module card with published items and final grade.

### 2. Documents
- On test results and gradebook pages: "Documents" menu → Exam record sheet, Student result
  sheet, Incident report (for terminated attempts) — language picker, generates PDF, opens in a
  new tab (same-origin blob), shows verification QR info.
- Public verification page `/verify/:docId` (anonymous, calls `GET /api/v1/documents/verify/{docId}`): "Document valid / not valid", issue date,
  type — no personal data.

### 3. Appeals
- Student result review: "Appeal this question" button (when allowed) → dialog with text and the
  remaining window ("2 days left"); appeal status chip on the question.
- Teacher `/teacher/tests/:id/appeals`: inbox with filters (open/resolved), each appeal shows the
  question, student answer, correct answer, student text; actions Accept (with optional regrade
  points) / Reject with reply; "Accept for all students" for broken questions (shows impact preview).

### 4. Essay grading assistant (F24, only when flag on)
- In attempt detail essay cards and in a **"Grade essays" queue** (one question across all
  students, keyboard shortcuts J/K next/prev): AI suggestion panel (suggested points,
  justification, rubric matches) with "Accept" / "Edit & accept" / "Ignore". Banner: "AI suggestions
  are hints; you are responsible for the grade."

### 5. Notifications (F16)
- Bell icon with unread badge (real-time via `/hubs/notifications`), dropdown list with icons and
  relative time, "Mark all as read", link to the related page; full page `/notifications` with
  filters; preferences page (event × channel toggles). Toasts for high-priority events
  (violation in my running exam).

### 6. Co-teachers
- Module Settings → "Teachers" tab: owner + collaborators with roles (Editor/Grader/Viewer), add
  via teacher search, change role, remove. UI hides actions the user's role cannot perform (server
  still enforces).

### 7. Admin settings area
- `/admin/settings`: college profile (name, logo upload, time zone), grading scales editor (bands
  table with validation: no gaps/overlaps, preview), semesters & academic years, named networks
  (CIDR list with validation and "your current IP" helper), retention periods, email (SMTP status
  test button), AI (enable, quotas, essay-assist flag with a privacy warning), feature flags list.
- `/admin/privacy`: privacy policy editor per language with versioning (publishing a new version
  forces re-consent), data requests (export / erase) list and actions.
- First-login **consent screen** for all users (policy text in their language, "I agree"), blocks
  the app until accepted.


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

**Motion zone:** work screens.
- **Gradebook:** dense sticky grid (R2 density), status icons per cell, numbers `tabular-nums`.
- **Documents menu:** document cards may use a very subtle **Glare Hover**; verification page
  `/verify/:docId` is minimal — static shield logo, valid/invalid with icon + text.
- **Notifications:** bell dropdown list via **Animated List**; toasts follow the motion tokens.
- **Admin settings = R9:** icon rail + second-level section menu + rows "label and description on
  the left — value and *Edit* on the right"; college logo upload shows the current `apec.svg`.
- **Essay queue:** J/K navigation switches instantly (no slide); AI suggestion panel uses the
  "AI hint" pill.
- **Consent screen:** static, editorial typography (Notion), equal-weight buttons.

## Acceptance criteria
- Gradebook shows correct Kazakhstan letters/GPA; publishing makes items visible to students and
  sends notifications in real time.
- Appeal flow end-to-end (student → teacher accept with regrade → student sees updated score).
- Admin changes grading scale bands with validation; invalid overlaps are blocked.
- Consent screen appears on first login and after a policy version bump.
