# APEC Shield — Backend (ASP.NET Core 10)

Clean Architecture solution for the APEC Shield exam platform API.

```
src/
  ApecShield.Domain          entities, value objects, domain rules (no dependencies)
  ApecShield.Application     use cases, DTOs, validators, ports
  ApecShield.Infrastructure  EF Core / SQL Server, Identity, storage, external clients
  ApecShield.Api             HTTP endpoints, SignalR hubs, middleware, composition root
tests/
  ApecShield.UnitTests       domain, application and architecture tests
  ApecShield.IntegrationTests  in-memory API host (WebApplicationFactory) + SQL Server
```

## Prerequisites
- .NET SDK 10.0.4xx (`global.json`)
- SQL Server 2022+ — for development the bundled **LocalDB** `(localdb)\MSSQLLocalDB` is used
  (see `appsettings.Development.json`).

## First run (development)
```powershell
cd apec-shield-backend/src/ApecShield.Api
# 32 random bytes, base64 — stored in your user profile, never in the repository
dotnet user-secrets set "Jwt:SigningKey" "<base64-32-bytes>"
dotnet user-secrets set "Security:IpHashKey" "<base64-32-bytes>"
# one-time secret for creating the single Admin at /setup (at least 32 characters)
dotnet user-secrets set "Bootstrap:AdminSecret" "<random-32+-chars>"
dotnet run --launch-profile https
```
- API: `https://localhost:7266` (http `5204`) · health: `/health/live`
- API reference (Development only): `/scalar` · OpenAPI document: `/openapi/v1.json`

The app **refuses to start** when a required secret or the connection string is missing.

In Development the database is migrated on start-up (`Seed:MigrateOnStartup`). To create demo
accounts set `Seed:DemoData` to `true` (e.g. `dotnet user-secrets set "Seed:DemoData" "true"`):
two teachers, five students, a group and a module are created, and their **random** passwords are
printed once to the console. No user is ever seeded with a fixed password; the single Admin is
created by the bootstrap flow (backend prompt 03).

## Authentication (summary)
- Access JWT (10 min) and rotating refresh token live only in HttpOnly, Secure, SameSite=Strict
  cookies (`as_access`, `as_refresh` on `/api/v1/auth`); no token is ever in a response body.
- CSRF: call `GET /api/v1/auth/csrf` once, then send the `XSRF-TOKEN` cookie value in the
  `X-XSRF-TOKEN` header on every POST/PUT/PATCH/DELETE.
- MFA (TOTP) is mandatory for Admin and Teacher; until enrolled they get a limited session that
  can only enroll. Temporary passwords give a limited session that can only change the password.
- First start: `GET /api/v1/setup/status` → `POST /api/v1/setup/admin` with the bootstrap secret.
  After that the endpoint is 404 forever; a filtered unique index allows only one Admin.

## Exam engine (summary)
- The server is the only authority for time, state and violations. Student API: `/api/v1/me/*`;
  exam session cookie `as_exam` (HttpOnly, `Path=/`) is required by every exam call and by the hub.
- Questions are served one at a time with per-attempt opaque option ids; keys never leave the server.
- Time per question = sum of server-side visits; every exam response carries `X-Server-Time`.
- SignalR hub `/hubs/exam`: one connection per attempt (a second tab = `MultipleSessions`), heartbeats
  every 5 s cross-checked against reported events.
- Background sweep (every `Exam:SweepIntervalSeconds`): auto-submit after deadline + 5 s grace,
  `TerminatedConnectionLost` after the test's heartbeat timeout. Safe with several instances
  (row lock per attempt).

## Tests
```powershell
dotnet test --solution apec-shield-backend.slnx
```
Tests run on Microsoft.Testing.Platform (xUnit v3). Integration tests create a throw-away
database per test class on LocalDB (or on the server in `APECSHIELD_TEST_SQL`, e.g. a Docker
container in CI) and drop it afterwards.

## Conventions
See `../ENGINEERING_STANDARDS.md`. Highlights: warnings are errors, analyzers (NetAnalyzers,
Meziantou, Sonar), central package versions in `Directory.Packages.props`, lock files committed,
one type per file, `Result<T>` for expected failures, stable error codes in problem details.

## Database
```powershell
dotnet ef migrations add <Name> --project src/ApecShield.Infrastructure --startup-project src/ApecShield.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/ApecShield.Infrastructure --startup-project src/ApecShield.Api
```
- Row-level security, session context and least-privilege logins: [docs/database-security.md](docs/database-security.md).
- Production setup: `../deploy/sql/01_logins_and_roles.sql` → migrations as `apec_migrator` →
  `../deploy/sql/02_post_migration_permissions.sql`. The API connects as `apec_app` (never `db_owner`).
- Only `FromSql` / `SqlQuery` / `ExecuteSql` with interpolated parameters; `*Raw` APIs fail a test.
