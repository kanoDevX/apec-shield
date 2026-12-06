# APEC Shield — Operations runbook

This runbook is for the person who runs APEC Shield at the college. It covers the single-host Docker deployment in
[`../../deploy`](../../deploy): first run, database jobs, backups, data retention, key rotation, exams during an
outage, and monitoring. Security controls are described in [SECURITY.md](SECURITY.md), and the database
permission model in [database-security.md](database-security.md).

## 1. The stack

| Service | Image | Network | Port |
|---|---|---|---|
| `nginx` | `nginxinc/nginx-unprivileged` (TLS 1.2/1.3) | `public`, `web` | **443, the only published port** |
| `api` | `apec-shield-api` (chiseled .NET 10, non-root UID 1654, read-only root FS) | `web`, `data`, `ai` | none |
| `sqlserver` | SQL Server 2022 | `data` (internal) | none |
| `ai-service` | `apec-shield-ai` (profile `ai`, not built yet) | `ai` (internal), `ai-egress` | none |
| `db-init` → `migrator` → `db-permissions` | one-shot jobs, run on every `up` (idempotent) | `data` | none |

- The `web`, `data` and `ai` networks are `internal: true`, so the API and SQL Server cannot reach the internet. Only
  the AI service has an egress network, which it needs for OpenRouter.
- nginx returns 404 for `/api/v1/internal/*` and `/health/ready`. The AI service sends its callbacks straight to the
  API on the `ai` network, and the API accepts them only from that subnet (`AiService:CallbackAllowedNetworks`).
- The API container can write in exactly three places: `/data/storage` (uploads, volume `storage`), `/data/keys`
  (Data Protection key ring, volume `dpkeys`) and `/tmp` (tmpfs).

## 2. First run

1. **Prepare the host.** Install Docker Engine with the Compose plugin and point DNS for the public host name at the
   server. Then:
   ```bash
   cd deploy
   cp .env.example .env && chmod 600 .env
   mkdir -p secrets/tls backups
   ```
2. **Fill in `.env`.** Replace every `<placeholder>`. Generate the secrets with `openssl rand -base64 32` (for JWT
   and the IP hash key) or `openssl rand -hex 32` (for the AI secrets). The three AI values must all be different.
3. **Certificates:**
   - **TLS:** put `fullchain.pem` and `privkey.pem` for `PUBLIC_HOST` in `secrets/tls/`.
   - **Data Protection:** this certificate encrypts the key ring at rest and is required on Linux. Create it with
     `openssl req -x509 -newkey rsa:3072 -nodes -days 3650 -subj "/CN=apec-shield-dataprotection" -keyout dp.key -out dp.crt`,
     then `openssl pkcs12 -export -inkey dp.key -in dp.crt -out secrets/dataprotection.pfx`. Use the
     `DATAPROTECTION_CERT_PASSWORD` value when it asks for an export password.
   - Delete `dp.key`, and make the PFX readable by UID 1654: `chown 1654 secrets/dataprotection.pfx && chmod 400 …`.
4. **Start:** `docker compose up -d --build`. The jobs run in order:
   - `db-init` creates the database and the logins `apec_app` and `apec_migrator`.
   - `migrator` applies the EF Core migrations bundle as `apec_migrator`.
   - `db-permissions` adds the object-level permissions that need the migrated schema.
   - `api` and then `nginx` start only after every job has succeeded. Check with `docker compose ps`; the jobs
     should show `exited (0)`.
5. **Create the Admin.** Open `https://PUBLIC_HOST/setup` (API: `GET /api/v1/setup/status`, then
   `POST /api/v1/setup/admin`) and enter the `BOOTSTRAP_ADMIN_SECRET`. Enrol TOTP straight away, then store the
   recovery codes and the TOTP shared key offline.
6. **Remove the bootstrap secret.** Empty `BOOTSTRAP_ADMIN_SECRET` in `.env` and run `docker compose up -d api`.
   The setup endpoint is already 404 for good once the Admin exists, but the secret should not stay in the
   environment.
7. **Keep everything in sync.** The AI service, when it exists, gets `AI_INBOUND_SECRET`, `API_CALLBACK_SECRET`
   and `OPENROUTER_API_KEY`. Start it with `docker compose --profile ai up -d`.

The API never migrates the database outside Development. If you start a new release without running `migrator`, the
schema mismatch shows up as failing requests, never as silent changes.

## 3. Database jobs

- **Migrations.** Each release ships an EF Core bundle (`dotnet ef migrations bundle`, Dockerfile target
  `migrator`). It takes its connection from `APECSHIELD_MIGRATIONS_CONNECTION` and logs in as `apec_migrator`
  (`db_ddladmin`). To run it on its own: `docker compose run --rm migrator`.
- **Order for an upgrade:**
  1. Take a backup (see §4).
  2. `docker compose build`
  3. `docker compose up -d`. The jobs run before the new API starts.
- **Rollback.** Restore the pre-upgrade backup and start the previous image tag (`APP_VERSION`). Migrations are not
  written to run down.

## 4. Backups and restore tests

SQL Server Express has no SQL Agent, so schedule the backups with cron on the host.
Use `FULL` recovery so you can take log backups (run once):
`ALTER DATABASE [ApecShield] SET RECOVERY FULL;`

```bash
# /etc/cron.d/apec-shield. The sa password comes from the container's own environment and never appears in ps.
# Nightly full backup at 02:30:
30 2 * * *  root  cd /opt/apec-shield/deploy && docker compose exec -T sqlserver bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -Q "BACKUP DATABASE [ApecShield] TO DISK = N'"'"'/var/opt/mssql/backup/full_$(date +\%F).bak'"'"' WITH COMPRESSION, CHECKSUM, INIT"'
# Log backup every 15 minutes during the day:
*/15 7-20 * * *  root  cd /opt/apec-shield/deploy && docker compose exec -T sqlserver bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -Q "BACKUP LOG [ApecShield] TO DISK = N'"'"'/var/opt/mssql/backup/log_$(date +\%F_\%H\%M).trn'"'"' WITH COMPRESSION, CHECKSUM"'
```

- **Off-host copies.** Copy `BACKUP_DIR` off the host every night (another building, or encrypted cloud storage),
  and keep 30 days of copies.
- **What else to back up.** The database is not enough. Also back up:
  - the `storage` volume (question images);
  - the `dpkeys` volume and `secrets/dataprotection.pfx`. Without them, antiforgery and Identity tokens become
    invalid, and everyone has to log in again.
  - `.env`, kept somewhere other than the backups.
- **Monthly restore test.**
  1. Restore last night's full backup plus its logs into a scratch database:
     `RESTORE DATABASE [ApecShield_RestoreTest] FROM DISK = … WITH MOVE …, NORECOVERY`, then the logs `WITH RECOVERY`.
  2. Run `DBCC CHECKDB`.
  3. Compare row counts of `Attempts` and `AuditLogs` with production.
  4. Drop the scratch database and record the result.

## 5. Data retention (spec, backend prompt 09 §4)

| Data | Kept | Mechanism |
|---|---|---|
| Violation events, question visits | 3 years (`Retention:ExamEvidenceYears`, 1–10) | `DataRetentionService`, daily, batches of 5000 |
| Refresh tokens | until 30 days after expiry (`Retention:RefreshTokenDaysAfterExpiry`) | same job |
| AI import files | 24 h (`AiService:ImportFileRetentionHours`) | `AiImportFileCleaner`: the blob first, then its row |
| Attempts, scores, audit log | not deleted automatically | the audit log is append-only for `apec_app` |
| Notifications, e-mail delivery records | 180 days (`Retention.NotificationDays` setting, 7–3650) | same job (BE14) |
| Outbox messages | processed: 7 days; dead-lettered: 30 days | same job |
| Data export files | until downloaded, at most 24 h | same job |
| Deactivated accounts | anonymised after 5 years (`Retention.DeactivatedAccountYears`, 200 per run) | same job; records the college must keep stay, linked to "Deleted user" |

BE14 moved the evidence period to the `Retention.ExamEvidenceYears` setting (Admin → settings); the configuration
value is the fallback. See [COMPLIANCE.md](COMPLIANCE.md).

The purge job runs as role `System`, because row-level security allows only that role to delete exam evidence. Its
log line is `Retention purge: {Violations} violation events, {Visits} question visits, {Tokens} refresh tokens`.

## 6. Key rotation

Rotate at least once a year, and straight away if a value may have leaked (for example a lost laptop, a leaked
`.env`, or a former staff member who had access).

### JWT signing key (`kid`)

1. Copy the current `JWT_SIGNING_KEY` and `JWT_KEY_ID` into `JWT_PREVIOUS_SIGNING_KEY` and `JWT_PREVIOUS_KEY_ID`.
2. Set a new `JWT_SIGNING_KEY` and a new id (`k1` → `k2`), then run `docker compose up -d api`. New tokens carry
   `kid=k2`, and tokens that are still live with `kid=k1` keep validating.
3. After the access-token lifetime (10 min), every access token has been re-issued. Wait one more working day for
   safety, then empty the two `PREVIOUS` values and restart.

In an emergency (the key leaked), skip step 1. Every session is cut at once and users log in again. Avoid doing this
during an exam: students in an exam would lose their session.

### HMAC secrets between the API and the AI service (dual-key window)

- **Callbacks (AI → API), `API_CALLBACK_SECRET`:**
  1. Move the current `API_CALLBACK_KEY_ID` and `API_CALLBACK_SECRET` to `API_CALLBACK_PREVIOUS_KEY_ID` and
     `API_CALLBACK_SECRET_PREVIOUS`.
  2. Set a new secret and id (`ai-1` → `ai-2`), then restart the API. It now accepts both.
  3. Give the AI service the new id and secret, and restart it.
  4. After an hour (well past the longest job), empty the `PREVIOUS` values and restart the API.
- **Requests (API → AI), `AI_INBOUND_SECRET`.** Same idea in the other direction: the AI service must accept the
  old and the new key id for the window. Then change `AiService:KeyId` (`api-1` → `api-2`) and `AI_INBOUND_SECRET`
  on the API.
- **`PSEUDONYM_PEPPER`.** Changing it only changes the pseudonyms of new jobs, because each job stores its own
  mapping. It is safe at any time when no AI job is `Running`.

### OpenRouter key

Create a new key in the OpenRouter dashboard, put it in `OPENROUTER_API_KEY`, run
`docker compose --profile ai up -d ai-service`, then revoke the old key there. Only the AI service holds this key.

### Other secrets

| Secret | How to rotate |
|---|---|
| `IP_HASH_KEY` | IP hashes recorded earlier can no longer be compared with new ones; rotate between terms. |
| `DATAPROTECTION_CERT_*` | Add the new PFX, restart, and keep the old PFX until the key ring has rolled over (90 days). |
| SQL logins | `ALTER LOGIN [apec_app] WITH PASSWORD = …`, then change `SQL_APP_PASSWORD` and `docker compose up -d api`. Do the same for `apec_migrator` and `sa`. |

## 7. Power or network outage during an exam

When the classroom network or power drops, heartbeats stop. After the test's heartbeat timeout (20 s by default),
the sweep ends each attempt as **`TerminatedConnectionLost`**. This does **not** set the cheating flag. The answers
saved so far are kept, because every answer is saved on the server as the student goes.

1. Wait until the network or power is back and the students' computers can open the site.
2. In the results view, filter the test by status `TerminatedConnectionLost`.
3. For each attempt, call **Restore → `ResumeSameAttempt`** (`POST /api/v1/attempts/{id}/restore`, body
   `{ "mode": "ResumeSameAttempt", "extraMinutes": N, "reason": "Power outage in room 214, 10:40–10:55" }`):
   - the student keeps the time left plus `N` extra minutes (at least 60 s);
   - the test window is ignored for the resumed attempt;
   - the reason is required (≥ 10 characters) and goes into the audit log.
4. **Students still in the exam.** If some students lost only part of the time but their attempt is still running
   (a short drop under the heartbeat timeout), use **Add time to all** (`POST /api/v1/tests/{id}/add-time-all`,
   `{ "minutes": N, "reason": "…" }`). It adds minutes to every active attempt of the test.
5. **Students who ran out of time.** If the deadline passed during the outage, the attempt was auto-submitted with
   its saved answers. If that is unfair, use `GrantNewAttempt`: the attempt is voided, and a personal window of
   `Exam:GrantedAttemptWindowHours` is opened.
6. Students then log in again and open the test. It resumes on the same attempt, with the same questions, order
   and saved answers.

More than three restores for one student flag that student for review, so a real outage restored this way shows up
there too, with its reason.

If the **server** loses power, everything above still applies once it is back. Each committed answer is durable
in SQL Server, and the sweep picks up any deadlines that passed while the server was down.

## 8. Monitoring

- **Health:**
  - `/health/live` is public and checks only that the process is up. It is used by the container HEALTHCHECK
    (`dotnet ApecShield.Api.dll --health-check`). Check it with `docker compose ps`: the status should be `healthy`.
  - `/health/ready` checks SQL Server. It answers only on loopback inside the API container (nginx returns 404 for it),
    so an external monitor should watch `/health/live` through nginx plus the `sqlserver` container health, and alert
    on `Exam sweep failed` / database errors in the logs.
- **Logs.** The API writes compact JSON to stdout: `docker compose logs -f api`. Ship them to the college log
  system if there is one. They contain no passwords, tokens, cookies or answers (SECURITY.md #19).
- **Lost connections or cheating?** Each sweep logs
  `Exam sweep: {Submitted} auto-submitted, {Lost} ended for lost connection`.
  - Spikes of `Lost`:
    ```bash
    docker compose logs --since 3h api | grep -o '{.*}' | jq -c 'select(.Lost? > 0) | {t: .["@t"], lost: .Lost}'
    ```
  - **Many students at the same minute, in one room:** a network problem (Wi-Fi, switch, power). Restore them
    (§7) and fix the network.
  - **A single student, repeatedly, across tests:** more likely deliberate (cable pulled, airplane mode). Compare
    the attempt timeline with the violations (`TabHidden`, `WindowBlur`) and the integrity report before deciding.
  - **Also watch:** `AI callback rejected (…)` (a wrong secret or a replay), repeated `RATE_LIMITED` for logins
    (password guessing), and `Exam sweep failed`.
- **Disk.** Watch the `sqldata` and `storage` volumes and `BACKUP_DIR`. SQL Server Express stops at 10 GB per
  database.

- **Telemetry (BE14).** Set `OTEL_EXPORTER_OTLP_ENDPOINT` for the API and start `deploy/observability/`
  (see its README): Grafana on `127.0.0.1:3000` with the dashboards "exam operations" and "platform and AI" and
  alerts for terminations, 5xx, answer-save latency, outbox dead letters and AI failures. Without an endpoint
  nothing is exported.
- **Notification outbox.** Dead letters: `SELECT Id, Type, Attempts, LastError FROM OutboxMessages WHERE
  DeadLetteredAt IS NOT NULL` (as `sa`; RLS shows the table only to the System role). Fix the cause (e.g. SMTP), then
  reset `DeadLetteredAt`, `Attempts` and `NextAttemptAt` to retry; delivery is idempotent.
- **E-mail.** Configure `SMTP_*` in `.env`, then enable `Email.Enabled` (settings) and `EmailNotifications`
  (features). `Smtp:Security=None` is allowed only for a localhost relay.

## 9. Load check before a big exam session

`tests/load/exam-load.js` (k6) runs 300 students with heartbeats every 5 s against a staging instance. The target is
p95 answer save < 200 ms. See [tests/load/README.md](../tests/load/README.md). Never run it against production: it
creates accounts.

## 10. Legal go-live checklist (BE16)

1. Admin → settings: fill `College.LegalName`, `ShortName`, `Address`, `Bin` (12 digits), `ContactEmail`,
   `ContactPhone`, `DpoName`, `DpoEmail`, `SupportEmail`. The start-up log and the Admin overview list what is missing.
2. Admin → legal: review the seeded drafts (Privacy, Terms, Cookies × en/ru/kk); **have them reviewed by the
   college's lawyer**, correct them, then publish (`POST /api/v1/admin/legal/{kind}/{version}/publish`). Publishing
   Privacy or Terms makes everyone accept again on their next request — publish outside exam sessions.
3. Fill in the hosting and SMTP provider in `docs/SUBPROCESSORS.md` and publish it with the Privacy Policy.
4. Mark minors (`isMinor`) and record the signed guardian forms (`/admin/guardian-consents`, CSV import for many);
   minors without a form cannot sign in.
5. Check `Privacy.DataRequestDueWorkingDays` against the legal deadline the lawyer confirms.
6. After a dependency change, take `THIRD_PARTY_NOTICES.md` from the `sbom-and-notices` CI artifact and commit it.
