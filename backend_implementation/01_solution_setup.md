# Backend Prompt 01 — Solution Setup & Cross-Cutting Infrastructure

## Role
You are a senior .NET architect. You write production-grade, secure, idiomatic C# 14 / .NET 10 code.
Read the attached `PROJECT_SPEC.md` completely before writing anything; it is authoritative.

## Context
- Workspace: `APEC Shield/apec-shield/` contains a Visual Studio template: `apec-shield.slnx`
  and `apec-shield/apec-shield.csproj` (.NET 10 Web API, `RootNamespace=apec_shield`,
  `Microsoft.AspNetCore.OpenApi 10.0.x`, `WeatherForecastController`).
- Target: Clean Architecture solution for the APEC Shield API. Later prompts add features.

## Task
Restructure the solution and create the cross-cutting foundation. **No business features yet.**

### 1. Solution layout
```
apec-shield/
  apec-shield.slnx                         (update to reference the new projects)
  Directory.Build.props                    (Nullable=enable, ImplicitUsings, TreatWarningsAsErrors=true,
                                            AnalysisLevel=latest-recommended, LangVersion=latest)
  Directory.Packages.props                 (Central Package Management, pinned versions)
  global.json                              (pin .NET 10 SDK, rollForward=latestFeature)
  .editorconfig
  src/backend/
    ApecShield.Domain/          entities, enums, value objects, domain errors — no dependencies
    ApecShield.Application/     use-case services, DTOs, validators, interfaces (ports)
    ApecShield.Infrastructure/  EF Core, Identity, file storage, AI client, background services
    ApecShield.Api/             controllers/minimal APIs, hubs, middleware, Program.cs
  tests/
    ApecShield.UnitTests/
    ApecShield.IntegrationTests/
```
- Move/rename the template project into `ApecShield.Api` (namespace `ApecShield.Api`).
  Delete `WeatherForecast.cs` and `WeatherForecastController.cs`.
- Dependency rule: Api → Application, Infrastructure; Infrastructure → Application, Domain;
  Application → Domain. Domain references nothing. Enforce with an architecture test
  (NetArchTest or simple reflection test) in UnitTests.

### 2. Packages (use latest stable, permissive licenses only)
- `Microsoft.EntityFrameworkCore.SqlServer`, `.Design`, `.Tools` (10.x)
- `Microsoft.AspNetCore.Identity.EntityFrameworkCore`
- `Microsoft.AspNetCore.Authentication.JwtBearer`
- `FluentValidation` (+ `FluentValidation.DependencyInjectionExtensions`)
- `Serilog.AspNetCore`, `Serilog.Sinks.Console`, `Serilog.Sinks.File`, `Serilog.Enrichers.Environment`
- `HtmlSanitizer` (Ganss.Xss)
- `ClosedXML` (Excel export, later prompts)
- `Scalar.AspNetCore` (API reference UI, **Development only**)
- **Do NOT use** MediatR or AutoMapper (commercial licenses since 2025). Use plain application
  services and hand-written mapping extension methods.

### 3. Configuration
- Strongly typed options with `ValidateDataAnnotations().ValidateOnStart()`:
  `JwtOptions`, `CookieOptions`, `ExamOptions` (heartbeat seconds, grace seconds),
  `AiServiceOptions` (BaseUrl, HmacKeyId, HmacSecret, TimeoutSeconds),
  `FileStorageOptions` (RootPath outside web root, max sizes), `RateLimitOptions`,
  `BootstrapOptions` (one-time admin secret), `CollegeOptions` (Name, TimeZone=`Asia/Almaty`).
- `appsettings.json` contains **no secrets** — only structure and safe defaults.
  Secrets come from environment variables / User Secrets (dev) / a secret store (prod).
  Provide `appsettings.Development.json` placeholders and a `deploy/.env.example`.
- Startup must **fail fast** if a required secret is missing or too short
  (JWT key < 32 bytes, HMAC secret < 32 bytes).

### 4. Cross-cutting
- **Error handling:** `IExceptionHandler` + `AddProblemDetails()`; map domain errors to RFC 9457
  responses with `code` (string, UPPER_SNAKE) and `traceId`. Never expose stack traces or
  exception messages in production. Validation → 400 with `errors: [{ field, code }]`.
  Not found / not owned → **404** (do not reveal existence), forbidden role → 403, conflict → 409.
- **Result pattern:** `Result<T>` / `Error(code, type)` in Application; controllers translate.
- **Logging:** Serilog JSON to console; request logging middleware (method, route template,
  status, elapsed, userId, traceId). Implement a **redaction policy**: never log request/response
  bodies, `Authorization`, `Cookie`, `Set-Cookie`, query strings containing `token|code|password`.
  Add a `[Sensitive]` attribute + destructuring policy that masks marked properties.
- **Time:** inject `TimeProvider` everywhere (no `DateTime.UtcNow` in business code) for testability.
- **Current user:** `ICurrentUser` (UserId, Role, Language, IsAuthenticated) from claims.
- **API versioning:** route prefix `/api/v1` via route group.
- **OpenAPI:** built-in `AddOpenApi()`; map OpenAPI + Scalar **only in Development**.
- **Health checks:** `/health/live` (no deps) and `/health/ready` (SQL Server, AI service) —
  ready endpoint restricted to localhost/admin.
- **JSON:** camelCase, enums as strings, `DateTimeOffset` ISO-8601 UTC.
- **SPA hosting (prod):** `UseStaticFiles()` + `MapFallbackToFile("index.html")` for non-`/api`,
  non-`/hubs` paths; in development the Vite dev server proxies to the API.

### 5. Program.cs order (document it with comments)
Forwarded headers (trusted proxy only) → exception handler → HSTS (non-dev) → HTTPS redirection →
security headers middleware (placeholder, completed in prompt 08) → static files → routing →
rate limiter → authentication → authorization → antiforgery → endpoints/hubs → SPA fallback.

## Deliverables
- Full file tree with every file's content.
- `README-backend.md` in `src/backend/` with: prerequisites (.NET 10 SDK, SQL Server 2022+ or
  Docker), how to set User Secrets, how to run, how to add migrations.

## Acceptance criteria
- `dotnet build` succeeds with zero warnings; `dotnet test` runs the architecture test green.
- App starts with secrets set; refuses to start (clear log message) when JWT key is missing.
- `GET /health/live` → 200. Unknown route under `/api` → 404 ProblemDetails with `traceId`.
- No secrets in any committed file. No WeatherForecast remains.
