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
dotnet run --launch-profile https
```
- API: `https://localhost:7266` (http `5204`) · health: `/health/live`
- API reference (Development only): `/scalar` · OpenAPI document: `/openapi/v1.json`

The app **refuses to start** when a required secret is missing or too short.

## Tests
```powershell
dotnet test --solution apec-shield-backend.slnx
```
Tests run on Microsoft.Testing.Platform (xUnit v3).

## Conventions
See `../ENGINEERING_STANDARDS.md`. Highlights: warnings are errors, analyzers (NetAnalyzers,
Meziantou, Sonar), central package versions in `Directory.Packages.props`, lock files committed,
one type per file, `Result<T>` for expected failures, stable error codes in problem details.

## Migrations (from backend prompt 02)
```powershell
dotnet ef migrations add <Name> --project src/ApecShield.Infrastructure --startup-project src/ApecShield.Api
dotnet ef database update --project src/ApecShield.Infrastructure --startup-project src/ApecShield.Api
```
