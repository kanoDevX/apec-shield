# Frontend Prompt 09 — Question Bank, Draw Rules, Calculated Questions, Format Import/Export & AI Tools UI

## Role
Senior frontend engineer. Attach `PROJECT_SPEC.md` (**§13 F01–F06, F21–F23**),
`ENGINEERING_STANDARDS.md`, and code from frontend prompts 01–08. Backend: prompts 10, 11, 15.

## Task

### 1. Question bank `/teacher/bank`
- Three-pane layout: **category tree** (drag & drop to move, context menu create/rename/archive,
  counts, shared-category icon) | **question list** (virtualised; columns type icon, text preview,
  difficulty, tags, version, p-value, used-in N tests, source badge Manual/AI/Imported; search with
  highlight; filters: type, difficulty, tags, AI-created, unused) | **detail/editor** (reuses the
  builder editors from prompt 04).
- Bulk actions bar: move, tag, archive, add to test.
- **Version history drawer:** list of versions with author/date, side-by-side diff (word-level
  highlight), "Restore as new version".
- **Share category** dialog: pick co-teacher + role.

### 2. Test builder additions
- "Add from bank" modal: search/filter, multi-select, preview, shows version; added items show
  a bank link and "Update to vN" when outdated.
- **Draw rules** section: rule cards "Draw [5] questions from [Drilling ▸ Mud] (incl. subcategories)
  difficulty [Any] tags [..] points each [2]" with live pool size ("Pool: 42 ✓" / "Pool: 3 ✗ needs 5"),
  warning when pool < 2×count, balance-difficulty switch. Summary: "Each student gets 20
  questions, total 40 points, ~ 600 different combinations".

### 3. Calculated question editor (F05)
- Text editor with "Insert variable" (`{rho}` chips). Variables table: name, min, max, step,
  decimals, unit; validation inline.
- Formula input with monospace font, syntax highlighting of variables/functions, function
  palette (sqrt, ln, …), live parse errors from the preview endpoint with caret position.
- Tolerance (absolute/relative), answer decimals, unit, shared variable group.
- **Preview panel:** 5 generated samples (values → computed answer) refreshed on demand; shows
  the question exactly as a student would see it with values substituted in the test language.
- Petroleum examples as templates (hydrostatic pressure, Darcy flow rate, porosity, mud weight)
  with one click — localised.
- "Suggest variables with AI" (prompt 15 calculated-variants) for an existing Numeric question.

### 4. Per-question time limit
- Field visible only when the test is Linear; shows total minimum time vs. test duration warning.

### 5. Import/export formats
- Bank toolbar "Import" → choose format (auto-detect by extension) → upload → **preview report
  table** (item, status OK / Converted with loss / Unsupported, reason) → choose target category →
  import. "Export" category/selection → format picker.

### 6. AI tools (teacher-only lazy chunk; hidden when feature flags are off)
- **Generate from lecture:** upload lecture file, count, type checkboxes, difficulty mix slider
  (three-way), language, optional topic → same review screen as AI import (prompt 05) with an
  extra "Source quote" expandable under each question; insert into test or bank category.
- **Translate test:** choose target language → review side-by-side (original | translation,
  editable) → "Create translated copy".
- **Quality review:** button in the builder → issues panel grouped by question with severity,
  message and "Apply suggestion" (opens the editor pre-filled; never auto-applies).
- Every AI-created item shows an "AI" badge until edited and confirmed by the teacher.


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

**Motion zone:** work screens.
- **Bank three-pane:** category tree styled like R1 groups; list re-layout on filter with
  `useFlipList` (`absolute`, fade enter/leave); **Gradual Blur** on the scroll edges of the list;
  empty category = **Folder** component + one action. Bulk bar = shared floating action bar (R2).
- **Version diff:** word-level highlights with `brand-50` (added) / danger tint (removed) + markers.
- **Draw-rule cards:** pool status as icon + text ("Pool: 42 ✓" green, "Pool: 3 ✗" danger).
- **Calculated editor:** formula field and variable chips in Noto Sans Mono; preview samples table
  `tabular-nums`.
- **AI tools:** reuse the prompt-05 progress/review motion; quality-review issues appear grouped
  High → Medium → Low with a short stagger; "AI" badge = pill with icon + text.

## Acceptance criteria
- Teacher builds a test from 3 draw rules using bank categories and sees accurate pool sizes.
- Calculated editor catches a formula error with the exact position; preview shows 5 valid samples.
- Moodle XML import shows the preview report and imports into the chosen category.
- With AI flags disabled, no AI buttons render and the AI chunk is not loaded.
