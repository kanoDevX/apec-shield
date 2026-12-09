# Frontend Prompt 03 — Admin Panel

## Role
Senior frontend engineer. Attach `PROJECT_SPEC.md` (§3) and code from frontend prompts 01–02.
Backend endpoints: backend prompt 03 §6.

## Task — area `/admin` (Admin only)

### 1. Dashboard `/admin`
Cards: total teachers, students, groups, active attempts right now, AI queue status, accounts
locked out. Quick actions: "Create teacher", "Import students", "Create group".

### 2. Users `/admin/users`
- Tabs Teachers / Students. Table: full name, login, group (students), language, MFA status
  (staff), active, last login. Search (debounced), filters (group, active, locked), pagination,
  sort.
- Create user dialog: full name → login auto-suggested (editable, uniqueness checked on blur),
  role (Teacher/Student only — no Admin option exists), group (students), language.
  On success show a **one-time credentials panel**: login + temporary password with copy
  button and "Print slip" — warn that the password will not be shown again.
- Row actions (with ConfirmDialog + reason where the backend requires it): edit, reset password
  (shows new temp password once), unlock, reset MFA, deactivate/reactivate.
- Never keep temp passwords in React Query cache after the panel closes (clear state on close).

### 3. Bulk import `/admin/users/import`
Stepper: 1) download CSV/XLSX template (localised headers) → 2) upload (FileDropzone, ≤ 2 MB) →
3) dry-run report table (row number, data, errors highlighted; fix in file and re-upload) →
4) confirm → 5) result: count created + **"Download credential slips"** (one-time link; explain it
expires in 10 minutes). Slips: A4, 8 per page, cut lines, login, temp password, URL, short
instruction in the chosen language.

### 4. Groups `/admin/groups`
List + create/edit/archive; group detail with members table, add students (Combobox), remove.

### 5. Audit log `/admin/audit`
Read-only table: time, actor, action (localised label), entity, details (pretty JSON in a
drawer), filters by actor/action/date range. Export CSV (server-side).

### 6. Module ownership transfer
From a read-only modules list `/admin/modules`: "Transfer" → choose teacher + reason.

## UX rules
- Every destructive action uses ConfirmDialog; success/failure toasts; optimistic UI only where safe.
- Tables show empty states with a call to action.
- Fully translated en/ru/kk.


## Design inputs (`design-factor/`)
Attach `design-factor/README.md` and the files named below. Priority: this prompt and
`PROJECT_SPEC.md` → `design-factor/02_design_md.md` (brand overrides) → `design-factor/DESIGN-notion.md`
→ `design-factor/astryx/README.md` (motion). Brand = college green `#006837`, ink `#111412`
(full token table: `design-factor/reference/README.md`). References are cited as **R1–R11** by
their row in `design-factor/reference/README.md`; take layout ideas only, never their colours,
photos or copy. Every screen passes the anti-slop checklist in `design-factor/hallmark/README.md`.

**Motion zone:** work screens.
- **Dashboard** (R4): greeting line + row of KPI tiles (numbers with `useCountTo` once on first
  view), "Today" cards with a "View all" link, quick-action buttons (one primary). No pie charts,
  icon-above-label tiles or six charts per screen — R3 is the anti-reference.
- **Users / Groups / Audit tables:** the shared Table (R2 + R6): bulk selection with the floating
  action bar, expandable row (e.g. group → members, user → last logins).
- **One-time credentials panel and slips:** login and temporary password in Noto Sans Mono, copy
  buttons, amber notice "shown only once" with icon + text.
- **Bulk import:** Stepper (template → upload → dry run → confirm → result); invalid rows
  highlighted with `danger-700` text + icon, not just a red background.
- **Audit details drawer:** pretty JSON in Noto Sans Mono; drawer enters `medium`, exits `exit`.
- Destructive ConfirmDialog with typed word uses `useShake` on mismatch.

## Acceptance criteria
- Admin can create a teacher, the teacher logs in with the temp password, is forced to change
  password and enroll MFA.
- Bulk import of a 100-row file with 3 invalid rows shows exact row errors; after fixing, creates
  100 users and the slips PDF prints correctly.
- There is no UI path that creates an Admin.
