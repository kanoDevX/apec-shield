# Frontend Prompt 06 — Student Area & Exam Lockdown Page (CORE)

## Role
Senior frontend engineer specialised in browser APIs and exam integrity. Attach
`PROJECT_SPEC.md` (**all of §6**, §8) and code from frontend prompts 01–05. Backend: prompt 05.

**Principle:** the browser *detects and reports*; the **server decides**. Never trust local state
for time, status or grading. Assume students will try to reload, switch tabs, open DevTools,
use a second tab/device, change the clock, or disconnect the network.

## Task

### 1. Student home `/student`
- "My tests" grouped by module (subject): cards with state badge from the backend (`Upcoming`
  with countdown to start, `Available`, `InProgress`, `ResumeAllowed` ("Your teacher restored
  access"), `Completed`, `Terminated` ("Ended due to a rule violation — contact your teacher"),
  `Missed`), duration, question count, attempts used/allowed.
- Results page per attempt (according to `ResultVisibility`).
- Profile: change password, UI language. No AI features anywhere.

### 2. Pre-exam page `/student/tests/:testId`
- Rendered in the **test language**. Title, instructions, duration, number of questions,
  availability end.
- **Rules card** generated from the test's anti-cheat settings, e.g.:
  "The test opens in full-screen. Switching tabs or windows, leaving full-screen, minimising or
  closing the browser will **end the test immediately**. Copy and paste are disabled. Your name
  is shown on the screen."
- **System check** (must pass before Start is enabled): Fullscreen API supported; page visible
  & focused; `screen.isExtended` (if available) → warn or block per `BlockExtendedDisplay`;
  server reachable (`GET /health/live`) and WebSockets supported (`'WebSocket' in window`); cookies enabled; browser supported
  (latest Chrome/Edge/Firefox/Safari; warn on mobile phones — small screens hurt).
- Access code input (if required). Checkbox "I have read and understand the rules".
- **Start button** handler (one user gesture): `await document.documentElement.requestFullscreen({ navigationUI: "hide" })`
  → `POST /me/tests/{id}/attempts` → navigate to `/exam/:attemptId`. If fullscreen is refused,
  explain and stay.

### 3. Exam page `/exam/:attemptId` (ExamShell — no navigation, no links)
**Rendering rules**
- Questions render **only while `document.fullscreenElement` is set and the page is visible**;
  otherwise a blocking overlay is shown. On first load without fullscreen (e.g. after resume),
  show a "Return to full-screen to continue" button (needs a user gesture).
- Header: test title, progress (answered/total), **server-synced countdown** (`deadlineAt − (Date.now() + serverOffset)`,
  offset from `X-Server-Time`; turns amber at 5 min, red at 1 min, announces via `aria-live`),
  connection indicator, "Finish test" button.
- **Watermark overlay**: semi-transparent repeated `watermarkText` + current time across the
  question area (CSS pointer-events none, regenerated every minute, not removable by simple CSS
  toggles because it is re-rendered by React each tick).
- Question navigator grid (Free mode): numbers with answered/unanswered/current states; Linear
  mode shows only "Next".
- Question components per type (shared with teacher preview): SingleChoice (radio cards),
  MultipleChoice (checkbox cards), TrueFalse, ShortAnswer, Numeric (locale decimal input),
  FillInTheBlanks (inline inputs), Matching (select per left item or drag), Ordering (drag +
  keyboard up/down), Essay (textarea with live word counter and limit).
- Each answer change → debounced (500 ms) `PUT …/answer`; status chip "Saved ✓ / Saving… /
  Not saved — retrying". Keep an outbox queue with retry; if saving fails > 30 s, show a warning.
  Navigating questions calls `GET …/questions/{position}` (server records timing).
- Finish: confirmation dialog listing unanswered questions → `POST …/submit` → exit fullscreen →
  result/thanks page.

**Detection & reporting (`useExamGuard` hook)**
| Signal | Listener | Report |
|---|---|---|
| Tab hidden / minimised | `document.visibilitychange` (`hidden`) | `TabHidden` immediately |
| Window lost focus | `window.blur` → start timer; `focus` → stop | if > `blurToleranceMs` → `WindowBlur` with duration; else `BriefFocusLoss` (log) |
| Left full-screen | `fullscreenchange` with no `fullscreenElement` (incl. Esc/F11) | `FullscreenExit` |
| Reload / close / navigate | `pagehide` + `beforeunload` | `navigator.sendBeacon('/api/v1/me/attempts/{id}/beacon', JSON)` → `PageUnload` |
| Second tab of same attempt | `BroadcastChannel('apec-exam')` ping + Web Locks API (`navigator.locks.request('exam-'+id, {ifAvailable:true})`) | `MultipleSessions` (server also detects via hub) |
| Extended display appears | `screen.addEventListener('change')` (where supported) | `ExtendedDisplay` |
| Blocked shortcuts | `keydown` capture: F12, Ctrl/Cmd+Shift+I/J/C, Ctrl/Cmd+U/S/P/F, Ctrl/Cmd+C/V/X/A (outside essay inputs for A), PrintScreen, Alt+Tab is not catchable (blur covers it) | `preventDefault` + `BlockedShortcut` (log) |
| Clipboard / context menu / drag / text selection | `copy`, `cut`, `paste`, `contextmenu`, `dragstart`, `selectstart` | `preventDefault` + `ClipboardAttempt` (log); CSS `user-select: none` on question area (inputs still usable) |
| DevTools heuristic | window size delta / debugger timing (heuristic only) | `DevToolsSuspected` (log only — never terminate on this) |

- Reports go through the SignalR hub (`ReportViolation`) with REST fallback; each report carries
  `clientTimestamp` and `durationMs`.
- `beforeunload` must **not** show a browser "Leave site?" prompt by itself (that would let the
  student cancel); the beacon is fire-and-forget.
- Handle hub server messages: `AttemptTerminated` → immediately hide questions, exit fullscreen,
  show the termination screen (localised reason, time, "Your answers up to this moment were saved.
  Contact your teacher if this was a mistake."); `Warning` → modal with warnings left (WarnThenTerminate
  mode, student must click "Return to test" which re-enters full-screen); `TimeAdjusted` → update
  countdown with a toast; `ForceSubmit` → submit flow.

**SignalR connection (`useExamHub`)**
- `HubConnectionBuilder().withUrl('/hubs/exam?attemptId=…').withAutomaticReconnect([0, 1000, 2000, 5000])`
  (cookie auth, same origin). Heartbeat every 5 s:
  `{ visible: document.visibilityState === 'visible', focused: document.hasFocus(), fullscreen: !!document.fullscreenElement, position, clientTime: Date.now() }`.
- Show "Connection lost — reconnecting…" overlay (questions hidden) during reconnect. If the
  server ended the attempt with `TerminatedConnectionLost`, show the matching screen.
- Clean up all listeners, timers and the hub on unmount.

**Resume after teacher restore**
- From student home, a `ResumeAllowed` test shows "Continue" → pre-exam rules → fullscreen →
  `POST …/attempts` (server resumes) → exam page restores position and saved answers from `GET …/state`.

### 4. Robustness & accessibility
- Works in Chrome, Edge, Firefox, Safari (Safari fullscreen API differences: use prefixed
  fallback `webkitRequestFullscreen` where needed and test). On iOS Safari, fullscreen for
  arbitrary elements is limited — detect and show "Use a computer or Android device for this test".
- Keyboard-only and screen-reader friendly exam (focus management on question change, labelled
  inputs, timer announcements at 10/5/1 min).
- No question content is cached in storage; React Query cache for exam data uses `gcTime: 0` and is
  cleared on exit.
- The exam bundle is a separate lazy chunk and contains **no teacher/admin/AI code**.


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

**Motion zone: exam — almost no motion.** `ExamShell` root has `data-shell="exam"` and the question
container `data-question` (the rule in `astryx/motion.css` disables all other animations).
- Allowed motion only: question change = opacity `fast` (175 ms), no slide; navigator "go to
  question N" via GSAP ScrollTo (instant under reduced motion); "Saved ✓" chip fade `fast`.
- **No** React Bits, backgrounds, Split/Scramble text, shake, sound, parallax or hover effects.
- **Timer:** Noto Sans Mono, `tabular-nums`, no per-second animation; colour changes calmly to
  amber at 5 min and danger at 1 min, always with text; `aria-live` once per minute.
- **Layout:** plain canvas `#F7F6F3`, one white question card, generous line height; watermark =
  ink `#111412` at low opacity. High-contrast and font-size options (prompt 10) only change tokens.
- **Student home** (R7 layout, flat fills — no gradient cards): KPI tiles (upcoming, completed,
  average), upcoming test cards with state pills and countdown in Noto Sans Mono.
- **Pre-exam:** rules card with icons; system check as a checklist (check icon + text per item).
- **Termination / warning screens:** calm, centred, danger text + icon, no shake or flashing.

## Acceptance criteria (Playwright e2e against the real backend)
- Start → answer → finish happy path; timer matches server deadline after reload attempt.
- Switching tab (`page.evaluate` dispatching visibility / opening new page) → attempt shows
  "terminated" and server status is `TerminatedViolation`.
- Exiting fullscreen → terminated. 800 ms blur with tolerance 1500 → not terminated.
- Opening the same attempt in a second tab → both end with `MultipleSessions`.
- Closing the page sends a beacon; server status becomes terminated.
- Changing the system clock (`page.clock`) does not change remaining time.
- Teacher restore → student continues with preserved answers.
- Copy/paste/context menu are blocked inside the question area; essay typing still works.
