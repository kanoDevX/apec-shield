# Backend Prompt 14 — Notifications, System Settings & Feature Flags, Observability, Compliance

## Role
Senior .NET platform engineer. Attach `PROJECT_SPEC.md` (**§13 F16–F19**, §10),
`ENGINEERING_STANDARDS.md` (§7 observability), and code from prompts 01–13.

## Task

### 1. Notifications (F16)
- **Outbox pattern:** domain events (`AttemptTerminated`, `AccessRestored`, `AppealCreated`,
  `AppealResolved`, `GradesPublished`, `TestOpened`, `AiJobCompleted`, `AccountCreated`, …) are
  written to an `OutboxMessage` table in the same transaction; a hosted dispatcher delivers them
  (at-least-once, idempotent consumers, retries with back-off, dead-letter after 10 failures).
- Channels via `INotificationChannel`: **InApp** (table `Notification` + SignalR
  `/hubs/notifications` push, unread counter) and **Email** (optional, SMTP via MailKit, templates
  per language with Scriban or Razor, plain text + HTML, no tracking pixels). Students without
  email get in-app only.
- User preferences per event type and channel (`NotificationPreference`); teachers can opt into
  "violation alerts" (default on for running exams).
- Endpoints: `GET /me/notifications` (paginated), `POST /me/notifications/{id}/read`,
  `POST /me/notifications/read-all`, `GET/PUT /me/notification-preferences`.
- Never put sensitive data in emails (no scores for other students, no temp passwords by email).

### 2. System settings & feature flags (F17)
- `SystemSetting` key/value with typed accessors and validation; cached (`IMemoryCache`,
  invalidated on change, ready for distributed cache). Keys: `College.Name`, `College.LogoFileId`,
  `College.TimeZone`, `Grading.DefaultScaleId`, `Retention.*`, `Ai.Enabled`, `Ai.DailyQuotaPerTeacher`,
  `Exam.DefaultHeartbeatTimeout`, `Privacy.PolicyVersion`, `Email.Enabled`.
- `FeatureFlag` (built on `Microsoft.FeatureManagement` with a DB-backed provider): flags
  `AiQuestionGeneration`, `AiTranslation`, `AiQualityReview`, `AiEssayAssist` (**default off**),
  `ExamSessions`, `QtiImport`, `EmailNotifications`. Endpoints guarded by
  `[FeatureGate]`; `GET /features` returns enabled flags for the current user's UI.
- Admin endpoints `/admin/settings`, `/admin/features`, `/admin/networks` (prompt 12),
  `/admin/grading-scales`, `/admin/semesters` — all audited with old/new values.

### 3. Observability (F18)
- OpenTelemetry: `AddOpenTelemetry().WithTracing(...)` (ASP.NET Core, HttpClient, SqlClient/EF
  Core, SignalR activity sources, custom `ApecShield.Exam` source) `.WithMetrics(...)` (runtime,
  ASP.NET Core, custom meters from ENGINEERING_STANDARDS §7) `.WithLogging()`; OTLP exporter
  configurable. Propagate `traceparent` to the AI service.
- For local dev: .NET Aspire dashboard container in `docker-compose.override.yml`; for
  production: OTLP → Grafana stack (Prometheus/Tempo/Loki) — provide `deploy/observability/`
  docker-compose + 2 dashboards JSON (API health, Exam live) + alert rules:
  answer-save p95 > 500 ms, 5xx rate > 1 %, `terminated_total{reason="ConnectionLost"}` > 5 in 2 min
  (likely network failure in a lab), AI job failures > 20 %, LLM budget < 10 %.
- Business audit vs. technical logs kept separate.

### 4. Compliance — Kazakhstan Personal Data Law (F19)
- **Data residency:** document in `docs/COMPLIANCE.md` that the production database, file storage
  and backups must be hosted on servers physically in Kazakhstan (college on-premise server or a
  Kazakhstan data centre/cloud). Only pseudonymised, non-personal data leaves the country (AI
  calls to OpenRouter, §7). Recommend legal review by the college.
- **Privacy notice & consent:** on first login (and when `Privacy.PolicyVersion` changes) users
  must accept the notice in their language → `ConsentRecord`. Endpoint `POST /me/consent`.
  Policy text managed by Admin (per language, versioned).
- **Retention jobs** (configurable): AI files 24 h; notifications 180 days; QuestionVisits &
  ViolationEvents 3 years; documents 30 days; deactivated accounts anonymised after N years
  (replace names with "Former student #…", keep grades for records).
- **Data subject requests** (Admin): export a user's data (JSON + PDF summary, zip, one-time
  link) and erase/anonymise (blocked while the user has records that must be kept by college rules;
  explain). All tracked in `DataRequest` + audit.
- **Access logging:** viewing another person's results/incident reports is audited.

## Acceptance criteria
- Event → in-app notification delivered in real time; a crash between commit and dispatch still
  delivers later (outbox test); duplicate dispatch does not duplicate notifications.
- Turning off `AiEssayAssist` hides and blocks the endpoint (403 `FEATURE_DISABLED`).
- Traces show one trace from browser request → API → SQL → AI service.
- New policy version forces re-consent; export/erase requests work and are audited.
