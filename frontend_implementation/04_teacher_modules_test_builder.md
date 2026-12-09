# Frontend Prompt 04 — Teacher Area: Modules, Student Access Lists & Test Builder

## Role
Senior frontend engineer with strong UX skills for non-technical users. Attach `PROJECT_SPEC.md`
(§4, §5, §6.1) and code from frontend prompts 01–03. Backend: prompt 04.

## Task — area `/teacher`

### 1. Teacher home `/teacher`
- "My modules" grid: subject name, code, #tests, #students, active attempts badge (live), last
  activity. Button "New module". Search, show archived toggle.
- "Today" panel: tests open now / starting today with quick links to live monitor.

### 2. Module page `/teacher/modules/:moduleId` (tabs)
- **Tests:** list with status badges (Draft/Published/Closed/Archived), availability window,
  duration, language flag (EN/RU/KZ), completion `submitted/assigned`, flagged count.
  Actions: open builder, publish, close, duplicate, archive.
- **Students:** access list table (name, login, group, added date, source group). "Add students"
  (Combobox multi-select search), "Add group" (select group → preview members → confirm),
  "Sync group" (shows diff added/removed before confirm), remove (blocked with message if attempt
  in progress). Counter "N students have access".
- **Results:** link to results per test (prompt 07). **Settings:** name, code, description, archive.

### 3. Test builder `/teacher/tests/:testId/edit`
Layout: left = question list (drag to reorder with dnd-kit, type icon, points, warning dot if
invalid); centre = question editor; right = test settings drawer. Autosave every change
(debounced 800 ms) with "Saved ✓ / Saving… / Conflict" indicator; handle 409 conflicts with a
"Reload / Overwrite" dialog using `rowVersion`.

**Test settings panel (grouped, with help tooltips, safe defaults pre-filled):**
- General: title, description, instructions (rich text), **language selector EN/RU/KZ (default EN)**
  with hint "Students will see the exam interface in this language".
- Timing: duration (minutes), available from/until (date-time pickers, Asia/Almaty), max
  attempts, passing %.
- Delivery: shuffle questions, shuffle options, questions per attempt (pool), navigation
  Free/Linear, result visibility (Hidden / Score only / Score and review after close), access code.
- **Anti-cheat** (highlighted card with shield icon): violation mode (Terminate immediately /
  Warn then terminate + max warnings), require full-screen, blur tolerance (slider 0–5000 ms,
  default 1500, explanation), block clipboard, block extended display, heartbeat timeout.
  Show a plain-language summary: "If a student switches tab or leaves full-screen, the test ends
  immediately and is marked as a violation. You can restore access afterwards."

**Question editor — one component per type from spec §5:**
- Common: rich text editor (limited toolbar matching the backend allowlist: bold, italic,
  underline, sub/sup, lists, code, table; **no raw HTML mode**), image upload (FileDropzone →
  `POST /files/question-images`, preview, alt text), points, difficulty, explanation (teacher only).
- SingleChoice/MultipleChoice: option rows (add/remove/reorder), mark correct (radio vs checkbox),
  partial-credit toggle for multiple choice.
- TrueFalse: two fixed options, choose correct.
- ShortAnswer: list of accepted answers (chips), case-sensitive toggle.
- Numeric: value, tolerance, unit.
- FillInTheBlanks: text editor with "Insert blank" button creating `[[b1]]` tokens rendered as
  pills; accepted answers per blank.
- Matching: pairs table (left/right); preview shows shuffled right side.
- Ordering: items in the correct order (drag to reorder).
- Essay: rubric, max words.
- Inline validation mirroring backend rules (zod schemas per type) + server errors mapped to fields.
- "Add question" menu with type icons and a one-line description per type; "Duplicate question";
  "Delete" with undo toast.
- Toolbar button **"Import with AI"** (opens prompt 05 flow) — visible to teachers only.

**Preview mode** `/teacher/tests/:testId/preview`: renders questions exactly as students see them
(same components as prompt 06, in the test language) but without lockdown and without saving;
banner "Preview — nothing is recorded".

**Publish:** button runs `POST /tests/{id}/publish`; shows checklist of problems returned by the
server with links to the offending questions. After publish, a read-only banner explains which
settings can still change (window, duration, close).

### 4. Locked state
If the test has attempts, editor turns read-only with a banner and offers "Duplicate as new draft".


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

**Motion zone:** work screens.
- **Teacher home:** module cards with a very faint **Spotlight Card** hover (R4 card rhythm);
  "Today" panel like R1/R4 (times in Noto Sans Mono, status pills, link to the live monitor).
- **Test builder = R5** (main reference): left numbered question list with type chip and a warning
  dot; centre question card with type dropdown, "Required"-style switches, question text + image,
  option rows with radio/checkbox, drag handle and delete, "+ Add answer" as a dashed button, footer
  row "Option order · Time · Points"; top bar "Back · Saved just now · Title · Preview · Publish".
  Purple accents from R5 become brand green; Publish is the single filled button.
- **Reorder:** `@dnd-kit` owns drag and keyboard; neighbours settle with `useFlipList` (`medium`).
- **Autosave chip** "Saved ✓ / Saving… / Conflict": fade `fast`, no layout shift.
- **Anti-cheat card:** shield icon, `brand-50` tint, plain-language summary; no glow or animation.
- **Publish checklist:** problems appear with a short stagger (High → Low), each links to its
  question. **Add question menu:** dropdown grows from its button, disappears instantly.
- Wizard for a new test (if used): React Bits Stepper. Empty module/test states: calm illustration
  or **Folder** component, one call to action.

## Acceptance criteria
- A teacher with no training can create a module, add a group, build a test with all 9 question
  types, set language RU, and publish in under 10 minutes (write a Playwright test for this flow).
- Reorder via keyboard works (dnd-kit keyboard sensor).
- XSS payload pasted into the rich-text editor is not executed in editor, preview, or results.
