# Compliance — personal data (backend prompt 14, F19)

This document describes what the platform does with personal data and how the college operates it. It is a technical
description, not legal advice: the college's lawyer or data protection officer should review it against the current
text of the Law of the Republic of Kazakhstan No. 94-V "On personal data and their protection" (21 May 2013) and the
college's own rules before go-live.

## 1. Where the data lives

- **Data residency.** The database, file storage, backups and logs run on servers the college controls, located in
  Kazakhstan (deployment in `deploy/`). Law 94-V requires personal data of citizens to be stored in databases located
  in Kazakhstan; do not move the database, the `storage` volume or backups to a foreign cloud.
- **What leaves the server.** Only the AI service sends text to an external model provider (OpenRouter), and only
  pseudonymised content: question text, answers and anonymous ids (HMAC with `PSEUDONYM_PEPPER`), never names, user
  names, e-mail addresses or IP addresses. AI features can be switched off entirely (`Ai.Enabled = false`) or per
  feature (Admin → features). Essay assist (BE15, off by default) sends students' essays for suggested grades:
  each essay goes with its attempt's pseudonym only, and e-mail addresses, links, IINs, phone numbers and the names
  and user names of the test's students and teacher are replaced by placeholders before it is sent. The AI only
  suggests a grade; a teacher confirms every one. Every AI request is audited without its content. E-mail notifications (off by default) go through the college's SMTP server and contain
  no scores or names of other people.
- **Telemetry.** Traces, metrics and logs go only to the college's own collector (`deploy/observability/`). Logs
  contain no passwords, tokens, cookies or answers; IP addresses are stored only as HMAC hashes.

## 2. Purposes and data categories

| Category | Examples | Purpose |
|---|---|---|
| Identity | full name, user name, e-mail, phone, group | sign-in, assigning tests, official documents |
| Exam records | attempts, answers, scores, grades, appeals, issued documents | assessment; official records the college must keep |
| Exam integrity evidence | violation events, question visits, hashed IP, integrity reports | fair examination, incident review |
| Notifications | in-app messages, e-mail delivery records | informing users about their results and requests |
| Consent | accepted policy version, language, time, hashed IP | proof of consent |
| Security log | audit log (who did what and when) | accountability, investigation |

## 3. Consent and the legal documents (BE14, extended in BE16)

- Three documents — **Privacy**, **Terms**, **Cookies** — per **version** and **language** (en / ru / kk), written in
  Markdown: Admin → legal, `PUT /api/v1/admin/legal/{kind}/{version}/{language} {title, body}`. The server renders
  them to sanitised HTML (raw HTML disabled, allow-listed tags, https/mailto links only). A version is **frozen** once
  published or once anyone has consented to it (`LEGAL_VERSION_IN_USE`); changes need a new version.
- Version 1 of each document is seeded on first start as an unpublished **draft template** with placeholders filled
  from settings (`{{College.LegalName}}`, `{{College.Address}}`, `{{College.Bin}}`, `{{College.DpoContact}}`, retention
  periods, the cookie table, the academic-integrity rules generated from the anti-cheat defaults). Empty settings show
  as `[not set: …]`. **Have these texts reviewed by the college's lawyer before publishing them.**
- Publishing: `POST /api/v1/admin/legal/{kind}/{version}/publish` (or setting `Privacy.PolicyVersion` /
  `Terms.Version` / `Cookies.Version`). For Privacy and Terms every user — including the Admin — must then accept the
  new version (`POST /api/v1/me/consent {version, language, kind}`); until then the API answers
  `403 CONSENT_REQUIRED`. Exam-taking routes are exempt, so a running exam is never interrupted. Cookies needs no
  acceptance (strictly necessary cookies only). Audited `LEGAL_DOCUMENT_PUBLISHED`.
- Documents are public and cacheable: `GET /api/v1/legal/{kind}?lang=` and `GET /api/v1/legal/{kind}/versions`.
- Each acceptance is stored as a `ConsentRecord` (user, version, language, time, hashed IP) and audited
  (`CONSENT_ACCEPTED`). Consent records are kept as proof, also after erasure.

## 4. Retention

| Data | Kept | How |
|---|---|---|
| Exam integrity evidence (violations, visits) | 3 years (`Retention.ExamEvidenceYears`, 1–10) | daily retention job |
| Notifications, e-mail delivery records | 180 days (`Retention.NotificationDays`) | daily job |
| Outbox messages | 7 days after delivery, 30 days when dead-lettered | daily job |
| Data export files | until downloaded, at most 24 h | daily job + one-time download |
| Deactivated accounts | anonymised after 5 years (`Retention.DeactivatedAccountYears`) | daily job |
| Refresh tokens | 30 days after expiry | daily job |
| Attempts, scores, grades, appeals, issued documents | not deleted automatically (official records) | manual decision of the college |
| Audit log | not deleted automatically (append-only) | manual decision of the college |

The periods are Admin settings (Admin → settings) and every change is audited with the old and new value.

## 5. Data subject requests

A user asks in the app (`POST /api/v1/me/data-requests {kind: Export|Erase}`) or the Admin records a request made in
writing (`POST /api/v1/admin/users/{id}/data-requests`). One open request per kind and person. The Admin processes
or rejects it (with a reason) in Admin → data requests; the person is notified either way.

- **Export (right of access).** A zip with `data.json` (profile, modules, attempts, violations, appeals,
  notifications, consents, own activity), `summary.pdf` (readable summary in the person's language) and
  `README.txt`. The download link `GET /api/v1/data-exports/{token}` is shown once to the Admin, works once, for the
  person or an Admin only, and expires after 24 h; only a SHA-256 hash of the token is stored.
- **Erasure.** Notifications, preferences, sessions and sign-in data are always deleted and the identity (name, user
  name, e-mail, phone) is always replaced by "Deleted user" (BE16). Exam records the college must keep (attempts and
  grades, appeals, issued documents, owned modules) stay, linked to the anonymous identity; the request is then
  completed as **Restricted** with a note "Anonymised. Kept (records the college must keep): …" and the person gets
  the explanation in their language. Consent records are kept as proof. Admin accounts cannot be erased this way
  (`DATA_ERASE_ADMIN_FORBIDDEN`): transfer the role first.
- Self-service requests may carry a `note` and are limited to **one a day** (`429 DATA_REQUEST_RATE_LIMITED`).
- **Deadline:** `dueAt` = request time + `Privacy.DataRequestDueWorkingDays` working days (default 10, Monday–Friday;
  public holidays are not known to the platform). Confirm the legal deadline with the college's lawyer.

## 6. Audit

Audited actions include sign-in events, every Admin change, `SETTING_CHANGED` and `FEATURE_FLAG_CHANGED` (with
before/after), `CONSENT_ACCEPTED`, `LEGAL_DOCUMENT_SAVED`, `DATA_REQUEST_CREATED|PROCESSED|REJECTED`,
`DATA_EXPORT_DOWNLOADED`, and views of another person's data: `RESULT_VIEWED` (a teacher opens a student's attempt)
and `INCIDENT_REPORT_VIEWED`. The audit log is append-only for the application's database login.

## 7. Breach handling

1. Contain: disable the affected accounts or features (Admin → features, `Ai.Enabled`), rotate secrets
   (OPERATIONS.md §6).
2. Investigate with the audit log, the application logs and traces (`deploy/observability/`).
3. Inform the college's data protection contact (`College.DataProtectionContact`, shown on `/about`), who decides on
   notifying the authorities and the people concerned within the legally required time.

## 8. Business details (BE16)

Settings `College.LegalName`, `College.ShortName`, `College.Address`, `College.Bin` (12 digits), `College.ContactEmail`,
`College.ContactPhone`, `College.DpoName`, `College.DpoEmail`, `College.SupportEmail`. They fill the legal templates,
the e-mail footer and `GET /api/v1/about`. While a required one is empty the API logs a warning at start-up and the
Admin overview lists it (`missingBusinessDetails`).

## 9. Minors and guardian consent (BE16)

No birth date is stored: the Admin marks a student as a minor (`isMinor` on create/edit, CSV column `IsMinor`). A minor
without recorded guardian consent cannot sign in (`403 GUARDIAN_CONSENT_REQUIRED`; the page tells them to contact the
college office; audited `LOGIN_BLOCKED_GUARDIAN_CONSENT`). The Admin records the signed paper form
(`PUT /api/v1/admin/guardian-consents/{studentId} {documentRef}`), revokes it with a reason (sessions end), lists
missing consents and records many at once from CSV — all audited. Teachers never see guardian documents, only whether a
student can sign in (`canSignIn`). Row-level security: `RowLevelSecurityV8` (see database-security.md).

## 10. Data minimisation (BE16)

Every personal field carries `[PersonalData(Purpose, Retention)]`; [DATA_INVENTORY.md](DATA_INVENTORY.md) is generated
from them (`dotnet run --project tools/DataInventory`). Unit tests fail when the file is stale or when an entity
property matches `Birth|Iin|Phone|Address|Passport|Photo|Location` without an allow-list entry (only the unused
Identity columns `PhoneNumber`/`PhoneNumberConfirmed` are allowed).

## 11. E-mail (BE16)

Notification e-mails carry `List-Unsubscribe: <https://…/api/v1/email/unsubscribe?t=…>, <mailto:…>` and
`List-Unsubscribe-Post: List-Unsubscribe=One-Click`, plus a localised footer with the college details, "Manage
notifications" and an unsubscribe link. The token is HMAC-signed `{userId, eventType|*, exp}` (60 days, key derived
from `Security:IpHashKey`). `GET` only shows a confirmation page (mail scanners prefetch links); `POST` unsubscribes
without login, idempotently, audited `EMAIL_UNSUBSCRIBED`. Transactional e-mails (account created, data request
completed) carry only the manage link.

## 12. Third parties, licences, wording and accessibility (BE16)

- Sub-processors and what each receives: [SUBPROCESSORS.md](SUBPROCESSORS.md).
- CI produces CycloneDX SBOMs, runs the licence gate (allow-list; exceptions with justification in
  [LICENSE_EXCEPTIONS.md](LICENSE_EXCEPTIONS.md)) and regenerates `THIRD_PARTY_NOTICES.md`
  (`GET /api/v1/legal/third-party`).
- Cookies: strictly necessary only (`GET /api/v1/legal/cookies/registry`); no consent banner is needed — adding any
  other category fails the tests until an opt-in mechanism exists.
- Wording: [UX_COPY_RULES.md](UX_COPY_RULES.md); CI fails on banned phrases ("cheat-proof", "100% защита", …).
- Image uploads need the teacher's rights confirmation (`rightsConfirmed=true`); question images need alt text
  (5–250 characters) before a test can be published.
