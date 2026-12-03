# Backend Prompt 16 — Legal, Privacy & Compliance Checklist (20 items)

## Role
Senior .NET engineer with privacy-engineering experience. Attach `PROJECT_SPEC.md` (**§14**,
§13 F16/F17/F19, §10), `ENGINEERING_STANDARDS.md`, and code from prompts 01–15. This prompt builds
on prompt 14 (consent, data requests, retention, settings) — **extend, don't duplicate**.

## Task

### 1. Legal documents (§14 #01 #02 #04)
- Entity `LegalDocument (Id, Kind Privacy|Terms|Cookies, Language en|ru|kk, Version, Title,
  BodyMarkdown, PublishedAt, PublishedBy, IsCurrent)`. Admin CRUD of drafts; **publishing** a new
  version of Privacy or Terms requires re-acceptance by all users (prompt 14 consent flow,
  `ConsentRecord.Kind` now `Privacy|Terms`).
- Public, anonymous, cacheable endpoints: `GET /api/v1/legal/{kind}?lang=` (current version) and
  `GET /api/v1/legal/{kind}/versions` (history list). Markdown rendered to sanitised HTML on the
  server (Markdig + HtmlSanitizer allowlist).
- Seed **draft templates** in en/ru/kk with clearly marked placeholders
  (`{{College.LegalName}}`, `{{College.Address}}`, `{{College.Bin}}`, `{{College.DpoContact}}`)
  that are filled from settings at render time. Templates say the service is free of charge
  (#03, #10) and contain the academic-integrity rules generated from the anti-cheat defaults.
  Add a banner in the admin UI data: "Have these texts reviewed by the college's lawyer".
- **Cookie registry (#04 #05):** a static `CookieRegistry` class listing every cookie the API sets
  (name, purpose, lifetime, category `StrictlyNecessary`), used (a) by the cookie-policy endpoint
  `GET /api/v1/legal/cookies/registry`, and (b) by a unit test that fails if the app sets a cookie
  not in the registry (scan `Set-Cookie` headers across integration tests).
  Assert that **no non-necessary cookie category exists**; adding one must fail CI until a consent
  mechanism is implemented.

### 2. Business details (#16)
- Settings keys (prompt 14): `College.LegalName`, `College.ShortName`, `College.Address`,
  `College.Bin` (12 digits, validated), `College.Email`, `College.Phone`, `College.DpoName`,
  `College.DpoEmail`, `College.SupportEmail`. Public endpoint `GET /api/v1/about` (non-sensitive
  subset). Startup warning + admin dashboard warning while required fields are empty.

### 3. Minors & guardian consent (#17)
- `StudentProfile.IsMinor` (bool; no birth date is stored — §14 #07) set on create/edit/bulk
  import (CSV column `IsMinor`). `GuardianConsent` table per §14.
- Login policy: a student with `IsMinor=true` and no `ConsentOnFile` → login returns
  `GUARDIAN_CONSENT_REQUIRED` (generic page explaining to contact the college office). Admin
  endpoints: record/revoke consent (`DocumentRef` = paper form number, reason on revoke), list
  missing consents, bulk record from CSV. All audited.
- Teachers never see guardian documents; they only see whether a student can log in.

### 4. Data minimisation (#07)
- Remove/avoid any field not in `docs/DATA_INVENTORY.md`. Add an architecture test that reflects
  over EF entities and fails when a property name matches personal-data patterns
  (`Birth|Iin|Phone|Address|Passport|Photo|Location`) without an allow-list entry.
- Generate `docs/DATA_INVENTORY.md` from attributes: `[PersonalData(Purpose = "...", Retention = "...")]`
  on entity properties + a small generator tool (`dotnet run --project tools/DataInventory`).

### 5. Emails (#18)
- Every notification email built by the prompt-14 email channel gets:
  - `List-Unsubscribe: <https://host/api/v1/email/unsubscribe?t=...>, <mailto:...>` and
    `List-Unsubscribe-Post: List-Unsubscribe=One-Click` headers;
  - a visible unsubscribe link in the footer (localised) + "Manage notifications" link.
  - Token: HMAC-signed `{userId, eventType|all, exp}` valid 60 days; `POST` endpoint performs
    one-click unsubscribe without login (CSRF-exempt by design, token-protected, idempotent),
    `GET` shows a confirmation page — never unsubscribe on GET (mail scanners prefetch links).
- Transactional/security emails are marked as such and only include the manage-preferences link.
- Footer contains college business details (#16).

### 6. Data subject requests (#20) — extend prompt 14
- Self-service: `POST /me/data-requests {kind: Export|Erase, note?}` (rate-limited 1/day),
  `GET /me/data-requests` with status and deadline (`DueAt = CreatedAt + configurable days`,
  default 10 working days — confirm legal deadline with the lawyer).
- Erase = anonymise personal fields, revoke sessions, delete optional data (email, notifications,
  preferences, consents except proof records), **keep** official academic records (attempts,
  grades) linked to an anonymised identity when the college must retain them; response explains
  this in the user's language.
- Notifications to the user on status change; audit everything.

### 7. Third-party & licence audit (#08 #19)
- CI produces CycloneDX SBOMs: `dotnet CycloneDX`, `@cyclonedx/cyclonedx-npm`, `cyclonedx-py`.
- Licence gate: allowlist MIT, Apache-2.0, BSD-2/3, ISC, OFL-1.1, MPL-2.0, Zlib, Unicode;
  anything else fails CI unless listed in `docs/LICENSE_EXCEPTIONS.md` with a justification.
- Generate `THIRD_PARTY_NOTICES.md` from the SBOMs; serve it at `/legal/third-party`.
- `docs/SUBPROCESSORS.md`: hosting provider (in Kazakhstan), SMTP provider (if used), OpenRouter
  and the model providers behind configured models — what data each receives.
- Image uploads: request field `rightsConfirmed=true` required (`RIGHTS_CONFIRMATION_REQUIRED`).

### 8. Truthful wording (#09 #11 #12)
- Backend-generated texts (emails, PDFs, legal templates) follow `docs/UX_COPY_RULES.md`.
- CI script scans `.resx`/templates/locale JSON for banned phrases (list in
  `tools/banned-phrases.txt`: "cheat-proof", "100% secure", "impossible to cheat", "AI detects
  cheating", "невозможно списать", "100% защита", "көшіру мүмкін емес" …) and fails on match.

### 9. Accessibility data (#13)
- Validation: a question with `ImageFileId` must have `ImageAltText` (5–250 chars)
  → `IMAGE_ALT_TEXT_REQUIRED`; importers (prompt 10, AI import) set a placeholder and a warning so
  the teacher fills it before publishing (publish blocked while missing).

## Acceptance criteria
- Publishing new Terms forces every user to accept again on next request (403 `CONSENT_REQUIRED`
  until accepted).
- The cookie-registry test fails when a new unregistered cookie is set.
- A minor without recorded guardian consent cannot log in; after Admin records consent, they can.
- Notification emails contain both unsubscribe headers; one-click POST unsubscribes; GET does not.
- SBOMs and `THIRD_PARTY_NOTICES.md` are produced in CI; a GPL dependency fails the licence gate.
- Erase request anonymises the user while official grades remain for records.
