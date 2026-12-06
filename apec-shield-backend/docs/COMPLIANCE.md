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

## 3. Consent and the privacy notice

- The Admin writes the privacy notice per **version** and **language** (en / ru / kk): Admin → legal,
  `PUT /api/v1/admin/legal/privacy/{version}/{language}`. HTML is sanitised. A version becomes **frozen** as soon as
  anyone has consented to it (`LEGAL_VERSION_IN_USE`); changes need a new version.
- Publishing: set `Privacy.PolicyVersion` to the new version (only possible when its text exists). From then on every
  user — including the Admin — must read and accept it (`POST /api/v1/me/consent`) before using the platform; until
  then the API answers `403 CONSENT_REQUIRED`. Exam-taking routes are exempt, so a running exam is never interrupted.
- The notice is public (`GET /api/v1/legal/privacy?lang=`), so it can be read before signing in.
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
- **Erasure.** Notifications, preferences, sessions and sign-in data are always deleted. The identity (name, user
  name, e-mail, phone) is replaced by "Deleted user" and the account closed — unless exam records the college must keep
  (attempts and grades, appeals, issued documents, owned modules) still refer to the person. Then the request is
  completed as **Restricted** with a note listing what was kept. Deactivate the account; once
  `Retention.DeactivatedAccountYears` has passed the retention job anonymises the identity while the records stay. Admin accounts cannot be erased this way
  (`DATA_ERASE_ADMIN_FORBIDDEN`): transfer the role first.
- Deadlines: answer requests within the period the law sets; the request list shows when each request was made.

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
