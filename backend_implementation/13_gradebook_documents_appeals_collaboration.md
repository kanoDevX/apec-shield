# Backend Prompt 13 — Gradebook, Official PDF Documents, Appeals, Semesters & Co-Teachers

## Role
Senior .NET engineer. Attach `PROJECT_SPEC.md` (**§13 F11–F15, §13.1, §13.2**),
`ENGINEERING_STANDARDS.md`, and code from prompts 01–12.

## Task

### 1. Academic structure (F14)
- `AcademicYear` ("2026–2027"), `Semester` (Autumn/Spring, dates). Admin CRUD. `Module.SemesterId`
  (required for new modules; migration assigns existing ones to a default semester).
- Teacher home filters by semester; "Archive semester" (Admin) archives all its modules
  (read-only, still reportable).

### 2. Co-teachers (F15)
- `ModuleCollaborator (ModuleId, TeacherId, Role)`: `Editor` (edit tests/questions, monitor,
  restore), `Grader` (grade essays, view results, resolve appeals), `Viewer` (read-only).
  Owner can do everything incl. managing collaborators and deleting.
- Replace "owner only" checks with `IModuleAccessPolicy.Can(user, moduleId, Permission)` and a
  permission matrix (unit-tested). Update RLS predicates to include collaborators.
- All actions audit *who* did it (not just owner).

### 3. Gradebook (F11)
- `GradebookItem (ModuleId, TestId, Weight 0–100, Aggregation Best|Last|Average)`; weights per
  module must sum to 100 for "final" view (warn otherwise).
- `GradingScale` with bands (§13.2 default, seeded); Admin can create scales; module picks one.
- Endpoints: `GET /modules/{id}/gradebook` → matrix students × items (percent, letter, status
  badges incl. violation/terminated), weighted total %, letter, GPA, traditional grade;
  `PUT /modules/{id}/gradebook/items`; manual adjustment `PUT /modules/{id}/gradebook/{studentId}`
  {adjustedPercent?, comment} (audited, shown as adjusted).
- **Grade publication:** results visible to students only after the teacher "publishes grades"
  per item (`GradesPublishedAt`), triggers notification (prompt 14).
- Student view `GET /me/gradebook` (only published items).
- Export XLSX of the gradebook (localised, CSV-injection-safe).

### 4. Official PDF documents (F12) — use **QuestPDF** (check community licence terms for
educational/non-profit use) with embedded Noto Sans (Kazakh glyphs)
- **Exam record sheet** (экзаменационная ведомость / емтихан ведомосы): college name/logo, semester,
  module, test, teacher(s), date, table № / student / group / score / % / letter / traditional
  grade / status, totals, signature lines (teacher, head of department), document number + QR
  code linking to a verification endpoint `GET /api/v1/documents/verify/{docId}` (anonymous, rate-limited; shows valid/invalid, type and issue date only).
- **Student result sheet:** one student, one test or the whole module.
- **Violation incident report:** student, test, attempt timeline (start, violations with
  server timestamps, termination), AI integrity summary and signals (marked "advisory"),
  restorations, teacher verdict, space for the student's explanation and signatures — for the
  disciplinary commission.
- All documents in en/ru/kk; generated on demand, stored for 30 days with SHA-256 for
  verification; access by module permission.

### 5. Appeals (F13)
- `POST /me/attempts/{id}/appeals {questionId, text 20–2000}` allowed when review is visible and
  within `AppealWindowDays` (test setting, default 3; 0 = disabled); ≤ 1 open appeal per question.
- Teacher/Grader: list `GET /tests/{id}/appeals?status=`, resolve `POST /appeals/{id}/resolve
  {decision Accept|Reject, reply, regrade?: {points}}` → accepting with regrade updates the score
  and the gradebook, audit, notification to the student.
- Bulk action: "Accept for all students" when a question was wrong (fix answer key → regrade
  everyone, prompt 06 regrade).

## Acceptance criteria
- Permission matrix tests: Grader cannot edit questions; Viewer cannot grade; Editor cannot
  delete module or manage collaborators.
- Gradebook weighted total and Kazakhstan letter/GPA mapping correct for boundary values
  (49.99 → F, 50 → D, 94.99 → A−, 95 → A).
- PDFs render Kazakh text correctly; verification QR returns "valid" for an untampered document.
- Appeal after window → `APPEAL_WINDOW_CLOSED`; accepted appeal regrades and notifies.
