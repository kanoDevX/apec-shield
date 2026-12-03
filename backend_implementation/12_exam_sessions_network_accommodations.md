# Backend Prompt 12 — Exam Sessions (Classroom Mode), Network Restriction, Accommodations & Test Kinds

## Role
Senior .NET engineer. Attach `PROJECT_SPEC.md` (§6, **§13 F07–F10, §13.1**),
`ENGINEERING_STANDARDS.md`, and code from prompts 01–11.

## Task

### 1. Test kinds (F10)
`Test.Kind = Exam | Quiz | Practice` with presets the teacher can still adjust:
| | Exam (default) | Quiz | Practice |
|---|---|---|---|
| Lockdown & violations | full, TerminateImmediately | full, WarnThenTerminate (2) | **off** (no fullscreen, no violations) |
| Attempts | 1 | 1–3 | unlimited |
| Feedback | after close | after submit | **instant per question** (correct answer + explanation after answering) |
| Gradebook | yes | yes | **never** |
| Exam session / network rules | allowed | allowed | not allowed |
Practice attempts are stored separately (`IsPractice`) and excluded from statistics by default.

### 2. Network restriction (F08)
- Admin manages `NamedNetwork` (e.g. "Computer lab 2: 10.12.2.0/24", "College Wi-Fi").
  Validate CIDRs (IPv4/IPv6), forbid `0.0.0.0/0`.
- `Test.AllowedNetworkIds[]`: if set, start/resume **and every exam request** checks the client
  IP is inside one of the ranges → `NETWORK_NOT_ALLOWED` (403 with friendly code).
- Client IP: from `HttpContext.Connection.RemoteIpAddress` after `ForwardedHeaders` middleware
  configured with **known proxies only** (never trust arbitrary `X-Forwarded-For`).
- Changing networks mid-attempt → terminating violation `NetworkNotAllowed` (add to violation types).
- Pre-exam check endpoint `GET /me/tests/{id}/eligibility` returns which conditions fail
  (network, window, attempts, session required) so the UI can explain before the student tries.

### 3. Exam sessions — classroom mode (F07)
- Teacher creates `POST /tests/{id}/sessions {room, lateJoinCutoffMinutes (0–60), requireSession: true}`.
  When a test has `RequireSession`, students can start **only** through an open session.
- **Rotating PIN:** `PinSecret` (random 160-bit). The current PIN is a 6-digit TOTP-like code
  (HMAC-SHA1/256 over 30-s time step, RFC 6238 style) → teacher screen shows it big on the
  projector; it changes every 30 s; server accepts current ±1 step. A friend at home cannot know it.
  Rate-limit PIN attempts (5/min per student, lock 5 min after 10 failures).
- Flow: session `Lobby` → students `POST /me/sessions/join {pin}` → appear in the lobby
  (hub `/hubs/monitor` event `LobbyJoined`) → teacher clicks **"Start for everyone"** →
  `Running`: server creates attempts for all lobby participants with the **same StartedAt**
  (deadline per student incl. accommodations) and pushes `SessionStarted` → students' exam pages open.
- Late join until `StartedAt + LateJoinCutoff` (deadline still counted from the student's own start
  or from session start — setting `LateJoinTimeMode = FromSessionStart|FromOwnStart`).
- Teacher can kick a participant from the lobby, pause the whole session (emergency: all
  attempts get `Paused` status — timer frozen, questions hidden, no violations counted) and resume.
  Add `Paused` to the attempt state machine (`InProgress ⇄ Paused`), with audit.
- Close session → no more joins; running attempts continue to deadline.

### 4. Accommodations & overrides (F09)
- `StudentAccommodation` (set by Admin, visible to teachers): `TimeMultiplier` (1.0–3.0) and/or
  `ExtraMinutes`, private note. Applied automatically to every Exam/Quiz.
- `TestOverride` per student or group (teacher): different window, duration, extra attempts,
  reason required. Resolution order: student override > group override > test settings; then
  accommodation multiplier applies to the resulting duration (document and unit-test the formula:
  `effective = round(baseDuration × multiplier + extraMinutes)`), capped by an absolute max (600 min).
- Overrides are shown in results and exports ("+50 % time").

## Acceptance criteria
- A student outside the allowed CIDR cannot start; a request with a spoofed `X-Forwarded-For`
  from an untrusted proxy is ignored (test).
- Wrong/old PIN rejected; current and previous step accepted; "Start for everyone" starts all
  lobby attempts within 1 s; pause freezes the countdown and blocks answers.
- Accommodation ×1.5 on a 40-min exam gives 60 min; student override beats group override (tests).
- Practice mode never records violations and never appears in the gradebook.
