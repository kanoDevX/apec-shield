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

## Acceptance criteria
- Admin can create a teacher, the teacher logs in with the temp password, is forced to change
  password and enroll MFA.
- Bulk import of a 100-row file with 3 invalid rows shows exact row errors; after fixing, creates
  100 users and the slips PDF prints correctly.
- There is no UI path that creates an Admin.
