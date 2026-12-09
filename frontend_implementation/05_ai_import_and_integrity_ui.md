# Frontend Prompt 05 — AI Assistant UI: Question Import Review & Integrity Reports (Teachers only)

## Role
Senior frontend engineer. Attach `PROJECT_SPEC.md` (§7, §12.4–§12.6) and code from frontend
prompts 01–04. Backend: prompt 07. **No AI feature may be reachable from student routes or
bundles** (lazy-loaded in the teacher chunk only).

## Task

### 1. "Import with AI" flow (from the test builder)
1. **Upload dialog:** FileDropzone (PDF, DOCX, TXT, XLSX, CSV, PNG, JPG; ≤ 10 MB), options:
   "Default points" (number), "Let AI suggest correct answers when the file has none" (off by
   default; explanation that suggested answers must be checked). Short tips: "Mark correct
   answers with *, bold, or an answer key at the end".
2. `POST /ai/import` → 202 jobId → progress screen polling `GET /ai/jobs/{id}` every 2 s
   (exponential back-off to 10 s, stop after 5 min with a retry button) or subscribe to
   `AiJobCompleted` on the monitor hub. Show stages (Uploaded → Reading file → Detecting
   questions → Ready) and a cancel button (just stops waiting).
3. **Review screen** (the most important part):
   - Summary: N questions found, detected language, warnings (e.g. "Scanned PDF — OCR used,
     check carefully").
   - List of draft questions, each as an editable card using **the same question editor
     components** as the builder; badges: type, confidence (High ≥ 0.85 / Medium / Low < 0.6,
     colour + text), answer source (`Marked` / `AI-suggested` (amber) / `Missing` (red)).
   - Each card: include checkbox (default on unless confidence Low), "Change type" dropdown,
     warnings list in plain language (translated codes), source page.
   - Filters: show only problems / only AI-suggested / only missing answers.
   - Bulk actions: select all, set points for selected, set difficulty.
   - **"Insert N questions"** is disabled while any included question has `Missing` correct answer
     or an unconfirmed `AI-suggested` answer (teacher must tick "I checked this answer").
   - Insert → `POST /tests/{testId}/questions/bulk`; show per-item server errors inline; on
     success navigate back to the builder with a toast "25 questions added".
4. Error states: unsupported file, file too large, daily AI limit reached (`AI_QUOTA_EXCEEDED`,
   show reset time), AI unavailable (offer retry later; manual creation still works).
5. Render all AI-produced text as **plain text / sanitized** (DOMPurify with the same allowlist as
   the backend) — AI output is untrusted input.

### 2. Integrity reports
- In the results table (prompt 07): `RiskBadge` column (Low/Medium/High/Not analysed/Pending).
- **Attempt integrity panel** (in attempt detail): risk score gauge 0–100, level, summary text
  (in teacher language), signals list: icon, plain-language title (translated from `code`),
  severity, evidence (e.g. "Answered in 4 s — class median 38 s") with links that highlight the
  question on the timing chart. Buttons: "Mark as cleared" / "Confirm concern" (+ note) →
  `PUT /attempts/{id}/integrity-verdict`. "Re-run analysis".
- Always visible disclaimer: "This is an automatic hint, not proof. Review the timeline before
  deciding." (translated).
- **Cohort view** `/teacher/tests/:testId/integrity`: table of suspicious pairs (student A,
  student B, level, shared wrong answers, timing sync, essay similarity) with a side-by-side
  comparison drawer of their answers per question. "Analyse class" button.
- Signal code dictionary (translations in `ai` namespace): `FAST_CORRECT_HARD`,
  `FAST_ANSWERS_OVERALL`, `IDLE_THEN_CORRECT`, `UNIFORM_TIMING`, `ANSWER_CHANGES_TO_CORRECT`,
  `SKIP_PATTERN`, `VIOLATIONS_PRESENT`, `BRIEF_FOCUS_LOSSES`, `NETWORK_CHANGED`,
  `SHARED_WRONG_ANSWERS`, `SYNCHRONIZED_ANSWERS`, `SIMILAR_ESSAY`, `PERFECT_SCORE_FAST`.


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

**Motion zone:** work screens; AI status is the one place for a subtle "working" effect.
- **Import progress:** Stepper (Uploaded → Reading file → Detecting questions → Ready) + one status
  line with **Decrypted Text** (static text under reduced motion). Optional MorphSVG
  "loader → check" at Ready.
- **Review screen:** draft cards appear with a 40 ms stagger (`ScrollTrigger.batch` for long lists);
  confidence and answer-source badges = pill with icon + text (`AI-suggested` amber `#B45309`,
  `Missing` danger `#B91C1C`). The "AI suggestion" label may use **Shiny Text**, sparingly.
  "Insert N questions" is the only filled button; it is disabled with a visible reason.
- **Integrity panel:** risk gauge and RiskBadge without animation; expanding signals animates
  height `medium`; the "hint, not proof" disclaimer is always visible, never collapsed.
- **Cohort comparison drawer:** two columns side by side, differences highlighted with
  `brand-50`/amber backgrounds plus text markers.

## Acceptance criteria
- Importing a sample DOCX with 20 mixed questions shows an editable review; teacher can fix and
  insert; inserted questions appear in the builder.
- Insert stays disabled until all missing/AI-suggested answers are resolved.
- A student account cannot load any AI route or chunk (Playwright: navigate as student → 404/403,
  and the AI chunk is never requested).
