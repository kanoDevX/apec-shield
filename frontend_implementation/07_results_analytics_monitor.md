# Frontend Prompt 07 — Results, Access Restoration, Live Monitoring, Statistics & Export

## Role
Senior frontend engineer with data-visualisation skills. Attach `PROJECT_SPEC.md` (§6.4, §7) and
code from frontend prompts 01–06. Backend: prompt 06. Use colour-blind-safe palettes; never
encode meaning by colour alone.

## Task

### 1. Test results `/teacher/tests/:testId/results`
- Summary cards: assigned, submitted, in progress, terminated (violation / connection lost),
  not started, average %, pass rate, flagged count.
- Table (one row per assigned student): name, group, `StatusBadge`, started, duration used,
  score / %, passed, violations (count + last type icon), `RiskBadge`, restores. Filters (status,
  group, risk, flagged only), search, sort, pagination. Row click → attempt detail drawer/page.
- Bulk: "Export Excel/CSV" (language selector), "Analyse class with AI" (prompt 05 cohort).

### 2. Attempt detail `/teacher/attempts/:attemptId`
- Header: student, status with reason, score, time used vs limit, start/end times, client info.
- **Action bar** (shown according to status):
  - **Restore access** (terminated attempts): dialog with mode radio
    "Let the student continue the same attempt (answers kept, remaining time X min)" /
    "Give a new attempt (this one is voided)", extra minutes (0–120), **reason (required)**,
    preview of the result ("Student will have 14 min"). Confirm → `POST /attempts/{id}/restore`.
  - Force end, Add time (in progress).
- **Violation timeline:** vertical list/timeline with type icon, localised label, server time,
  duration, action taken (Logged/Warned/Terminated) — terminating event highlighted red.
- **Timing chart:** horizontal bar chart (Recharts) of time per question vs class median
  (from statistics), questions coloured by correctness pattern + icons; click a bar → jumps to
  the question. Below: visit timeline (Gantt-like strip of QuestionVisits over the attempt
  duration, violations marked as vertical lines).
- **Answers:** per question card: question, student answer, correct answer, points (editable for
  essays: points input + comment → `POST /attempts/{id}/grade`), time spent, visits, changes.
- Integrity panel from prompt 05.
- Restoration history list (who, when, mode, reason).

### 3. Live monitor `/teacher/tests/:testId/live`
- Connect to `/hubs/monitor`, `JoinTest(testId)`, initial snapshot `GET /tests/{id}/live`.
- Grid of student tiles: name, online dot (heartbeat), progress bar answered/total, current
  question, time left, status; tile turns red with an animation on a violation and shows the type;
  toast + optional sound (off by default).
- Filters: all / in progress / terminated / not started. Counters on top.
- Actions per tile: add time, force end, open detail, restore (if terminated).
- "Add time to everyone" (power outage scenario) with reason.
- Reconnect handling; "last update" timestamp; works for 300 students without lag (virtualised grid).

### 4. Statistics `/teacher/tests/:testId/statistics`
- Score histogram, box-plot-like summary (min/median/max), pass rate donut, duration distribution.
- Item analysis table: question, type, p-value (difficulty), discrimination, avg/median time,
  "review question" flags with tooltips explaining what the numbers mean in plain language
  ("Only 12% answered correctly — the question may be unclear or the answer key wrong").
- Distractor analysis per choice question: bar per option with selection %.
- Module statistics `/teacher/modules/:moduleId/statistics`: tests overview, student × test
  matrix (heatmap of %), students at risk (low scores / multiple violations).

### 5. Student result page (student side)
According to `ResultVisibility`: status, score, passed; if review allowed (after close):
per-question correctness, correct answers, explanation.


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

**Motion zone:** work screens.
- **Live monitor = R8:** header card with the exam timer ring (Noto Sans Mono digits), exam meta
  (date, window, duration, marks, allowed delay); tiles Total / Active / Absent / Pending / Finished
  with **React Bits Counter** (odometer); student table/grid with status pills and filters. Add the
  R1 **heat grid** (question × student: answered / correct / violation) as an optional view.
  Blob backgrounds from R8 are not used.
- New violation: the tile/row highlights **once** (danger tint fading out, `slow`), never loops;
  sound stays off by default. Event feed may use **Animated List**.
- **Results:** summary KPI tiles (`useCountTo` once) + the shared Table with RiskBadge column.
- **Attempt detail:** `ScoreRing` recipe for the score; violation timeline (21st.dev `timeline`
  ideas); Recharts animate once on first show (`isAnimationActive` only on mount).
- **Charts:** palette = brand green, ink, amber, danger + neutral greys; colour-blind safe, with
  patterns/labels and the table toggle; readable in dark mode (dark primary `#4CC38A`).
- **Statistics heatmap:** sequential green scale from `brand-50` to `brand-700`, numbers in cells.

## Acceptance criteria
- Restore dialog creates the right request and the attempt row updates live.
- Live monitor shows a violation from a Playwright student within 2 s.
- Charts are readable in dark mode and have text alternatives (table toggle) for accessibility.
- Exported file downloads with the localised file name.
