# Backend Prompt 02 — Domain Model, EF Core, SQL Server & Row-Level Security

## Role
Senior .NET + SQL Server engineer. Attach `PROJECT_SPEC.md` (§4, §5, §6.4, §10 #01 #11) and the
code from prompt 01.

## Task
Implement every entity from `PROJECT_SPEC.md §4` in `ApecShield.Domain`, the EF Core mapping in
`ApecShield.Infrastructure`, the initial migration, and SQL Server **Row-Level Security**.

### 1. Domain rules (rich entities, private setters, factory methods, invariants)
- `Test`: can change questions only while `Status == Draft` **and** no attempts exist.
  `Publish()` requires ≥ 1 question, every question valid (choice types have ≥ 2 options and
  ≥ 1 correct; Numeric has value; ShortAnswer has ≥ 1 accepted answer; Essay has max words),
  `DurationMinutes` 1–600, `AvailableUntil > AvailableFrom`, `QuestionsPerAttempt ≤ question count`.
- `Attempt`: implements the state machine in spec §6.4 with explicit methods
  (`Submit`, `AutoSubmit`, `TerminateForViolation`, `TerminateConnectionLost`, `ForceEnd`,
  `AllowResume`, `Resume`, `Void`). Illegal transitions throw `DomainException(code)`.
- `AttemptQuestion.SetAnswer(...)` increments `AnswerChangeCount` when the answer actually changes.
- Answer payloads: polymorphic records (`SingleChoiceAnswer`, `MultipleChoiceAnswer`, …) serialized
  with `System.Text.Json` `[JsonPolymorphic]`/`[JsonDerivedType]` discriminator `type`.
  Same for `AnswerKey` types. Validate shape on input.
- Enums stored as strings (`HasConversion<string>()`, max length).

### 2. EF Core
- `ApecShieldDbContext : IdentityDbContext<AppUser, AppRole, Guid>`.
- One `IEntityTypeConfiguration<T>` per entity. Explicit lengths for all strings
  (e.g. FullName 150, SubjectName 200, Question.Text nvarchar(max) but validated ≤ 20 000 chars).
- `RowVersion` (`rowversion`) on Module, Test, Question, Attempt → optimistic concurrency.
- Soft delete: `IsArchived` for Module/Test; global query filter excludes archived where appropriate.
- Indexes (at least):
  - `ModuleStudent (StudentId, ModuleId)` unique
  - `Test (ModuleId, Status)`, `Attempt (TestId, StudentId, AttemptNumber)` unique,
    filtered unique index on `Attempt (TestId, StudentId) WHERE Status IN ('InProgress','ResumeAllowed')`
    → **guarantees one active attempt** at DB level
  - `AttemptQuestion (AttemptId, Position)` unique, `QuestionVisit (AttemptId, QuestionId)`
  - `ViolationEvent (AttemptId, ServerTimestamp)`, `AuditLog (At)`, `RefreshToken (TokenHash)` unique
- Sequential GUIDs for keys. `DateTimeOffset` → `datetimeoffset(3)`; store UTC.
- Interceptor `AuditableEntityInterceptor` fills CreatedAt/UpdatedAt using `TimeProvider`.
- No lazy loading. Use `AsNoTracking()` for reads, projections to DTOs.
- **Raw SQL rule:** only `FromSql`/`ExecuteSql` with interpolated parameters. Add a Roslyn
  analyzer rule or unit test that fails on `FromSqlRaw`/`ExecuteSqlRaw` usage with concatenation.

### 3. Row-Level Security (defense in depth behind application ownership checks)
- `SessionContextConnectionInterceptor : DbConnectionInterceptor` — on `ConnectionOpened(Async)`
  executes `EXEC sp_set_session_context @key=N'UserId', @value=@uid, @read_only=1;` and the same
  for `N'Role'`. Values come from `ICurrentUser`; background services use role `System`.
  Pooled connections are reset by `sp_reset_connection`, which clears session context; verify with
  an integration test that context never leaks between requests.
- Migration creates schema `Security` with inline table-valued predicate functions
  (`WITH SCHEMABINDING`) and a `SECURITY POLICY`:
  - `Modules`: Admin/System → all; Teacher → `OwnerTeacherId = UserId`; Student → exists in `ModuleStudents`.
  - `Tests`, `Questions`, `QuestionOptions`: through their Module.
  - `Attempts`, `AttemptQuestions`, `QuestionVisits`, `ViolationEvents`, `IntegrityReports`:
    Student → own; Teacher → attempts of tests in owned modules; Admin/System → all.
  - FILTER predicates for SELECT/UPDATE/DELETE and BLOCK predicates `AFTER INSERT`/`AFTER UPDATE`
    so a teacher cannot insert into another teacher's module.
  - Students must never read `Question.AnswerKeyJson` / `QuestionOption.IsCorrect`: the student
    API projects DTOs without them; additionally create a view or use column-level `DENY` for the
    app's student path if feasible — document the chosen approach.
- Provide a SQL script `deploy/sql/01_logins_and_roles.sql`: login `apec_app` (db_datareader,
  db_datawriter, EXECUTE on schema `Security` functions only, **no** `db_owner`, no DDL) and
  `apec_migrator` (DDL, used only by migrations in CI/CD). `AuditLogs` table: `DENY UPDATE, DELETE`
  to `apec_app`.

### 4. Seed data
- Seed roles (`Admin`, `Teacher`, `Student`). **Do not seed any user with a password.** The admin
  is created by the bootstrap flow in prompt 03.
- Development-only seeder (runs only when `ASPNETCORE_ENVIRONMENT=Development` and a flag is set)
  that creates demo teachers/students/groups with **random** passwords printed once to the console.

## Deliverables
Entities, configurations, DbContext, interceptors, initial migration (including RLS SQL in
`migrationBuilder.Sql`), SQL scripts, unit tests for domain invariants and the attempt state machine.

## Acceptance criteria
- `dotnet ef database update` creates the schema on SQL Server 2022 (Docker image
  `mcr.microsoft.com/mssql/server:2022-latest`).
- Unit tests cover every legal and illegal attempt transition.
- Integration test: with session context of Teacher A, querying Teacher B's module returns 0 rows
  **even through a raw `SELECT * FROM Modules`**; inserting a Test into B's module fails.
- Inserting a second active attempt for the same student/test violates the filtered unique index.
