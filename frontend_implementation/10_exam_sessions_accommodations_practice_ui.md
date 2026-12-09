# Frontend Prompt 10 — Exam Sessions (Classroom Mode), Accommodations, Practice Mode & Exam Accessibility

## Role
Senior frontend engineer. Attach `PROJECT_SPEC.md` (**§13 F06–F10, F20**), `ENGINEERING_STANDARDS.md`,
and code from frontend prompts 01–09. Backend: prompts 11–12.

## Task

### 1. Teacher: classroom session
- Test page → "Start classroom session": room name, late-join cutoff, time mode.
- **Projector view** `/teacher/sessions/:id/projector` (full-screen, high contrast, huge digits):
  current 6-digit PIN with a 30-s circular countdown, joined count, test title, instructions
  "Open APEC Shield → Join session → enter the code". Nothing sensitive on this screen.
- **Lobby control** `/teacher/sessions/:id`: live list of joined students (with group, network
  status OK/blocked), kick, "Start for everyone" (confirm with counts), then switches to the live
  monitor (prompt 07) with session controls: Pause all / Resume all (reason), Close session.

### 2. Student: join session
- Student home → "Join session" → 6-digit code input (large, numeric keyboard on tablets) →
  waiting room in the test language ("Waiting for your teacher to start…", rules card, system
  check, full-screen prompt ready) → on `SessionStarted` the exam opens automatically (the
  full-screen request needs a user gesture: show a big "Enter full-screen and begin" button that
  becomes active when the session starts; the timer starts server-side anyway — show it).
- Paused state: overlay "Exam paused by the teacher" with frozen timer; violations not reported
  while paused (but still detected for resume readiness).

### 3. Eligibility & network messages
- Pre-exam page calls `GET /me/tests/{id}/eligibility` and shows each failed condition with a
  plain explanation: "This test can only be taken from the college computer lab network",
  "Join the classroom session to start", "Available from 10:00".

### 4. Accommodations & overrides (teacher/admin)
- Admin: student profile → Accommodations card (time multiplier slider ×1.0–×3.0, extra minutes,
  private note).
- Teacher: test → "Overrides" tab: table of student/group overrides, add override dialog
  (student or group picker, window, duration, extra attempts, reason), effective duration preview
  ("40 min × 1.5 = 60 min"). Results tables show a `+50 % time` badge.

### 5. Test kind selector
- In test settings: three cards Exam / Quiz / Practice with icons and a short explanation of what
  changes; selecting one applies presets (teacher can still tweak allowed fields; Practice hides
  anti-cheat settings).
- **Practice mode student UI:** normal layout (no lockdown, no watermark), after answering each
  question show correct/incorrect + explanation, "Try again" at the end, progress history chart.

### 6. Per-question time limit (student)
- Small ring timer on the question card; at 10 s turns red; on `QuestionExpired` the answer locks
  and the next question loads with a short toast "Time for question 4 is over".

### 7. Exam accessibility options (F20)
- "Aa" button inside the exam header (does not leave full-screen): font size (100/125/150 %),
  high-contrast theme, increased line spacing, dyslexia-friendly font option (self-hosted).
  Stored per user in their profile (`PATCH /auth/me/preferences`), applied via CSS variables.
  Must not trigger blur/visibility violations (it is an in-page popover).


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

**Motion zones:** projector & student session = exam rules; practice mode and teacher screens = work.
- **Projector view:** ink `#111412` background, huge PIN in Noto Sans Mono, 30-s countdown ring
  (adapt the `ScoreRing` recipe; linear, no easing), joined count; nothing else moves.
- **Lobby:** joined students list may use **Animated List** (new row fades in once).
- **Join code input:** same 6-cell component as TOTP (prompt 02), including `useShake` on error.
- **Paused overlay / waiting room:** calm, static, exam-zone rules (`data-shell="exam"`).
- **Practice mode** (not lockdown): correct/incorrect feedback fades in `fast` with icon + text;
  final score with `useCountTo`; progress chart animates once.
- **Per-question ring timer:** progress only, red + text at 10 s; no pulsing.
- **Accessibility popover "Aa":** font size / high contrast / line spacing switch CSS variables
  instantly (no transition), stays inside full-screen.
- **Accommodations slider:** **Elastic Slider** only if it stays fully keyboard-accessible with a
  numeric input next to it; otherwise the plain slider.

## Acceptance criteria
- Playwright: teacher opens session, 3 students join with the projector PIN, teacher starts for
  everyone → all exam pages open; a PIN older than 60 s is rejected.
- Pause all shows the overlay and freezes timers for every student.
- Practice mode shows instant feedback and never shows lockdown UI.
- Accessibility options change rendering without ending the exam.
