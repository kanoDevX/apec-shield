# Database security (SQL Server)

APEC Shield protects data in three layers. Each one alone would stop most mistakes; together they
make a cross-tenant leak require three independent bugs.

| Layer | Where | What it guarantees |
|---|---|---|
| 1. Authorization policies + ownership checks | API / application | Every request is checked against the role and the resource owner. |
| 2. Row-level security (RLS) | SQL Server `Security.ApecShieldAccessPolicy` | Even a query without a `WHERE` clause (or raw SQL) only returns rows the caller may see; writes into foreign rows fail. |
| 3. Least-privilege logins | `deploy/sql/*.sql` | The API login cannot change the schema, disable RLS or rewrite the audit log. |

## How RLS knows the caller
`SessionContextConnectionInterceptor` runs on every opened connection:

```sql
EXEC sp_set_session_context @key = N'UserId', @value = @userId, @read_only = 1;
EXEC sp_set_session_context @key = N'Role',   @value = @role,   @read_only = 1;
```

- Values come from the authenticated user (`ICurrentUser`). Anonymous requests set nothing and
  therefore see **no** protected rows.
- Background services and start-up tasks call `SystemSessionScope.Activate()` → role `System`.
- `@read_only = 1`: nothing later on the same connection can change the identity.
- Pooled connections are reset by `sp_reset_connection` on reuse, which clears the session context.
  `RowLevelSecurityTests.SessionContext_DoesNotLeakBetweenPooledConnections` proves it with a
  one-connection pool.

## Policy (RowLevelSecurityV1)
| Table | Admin / System | Teacher | Student |
|---|---|---|---|
| Modules | all (Admin may transfer ownership) | own (`OwnerTeacherId`) | assigned (`ModuleStudents`) |
| Tests, Questions, QuestionOptions | read all; write: System only | own modules (read/write) | read in assigned modules; **no writes** |
| Attempts | all | attempts of tests in own modules | own only |
| AttemptQuestions, QuestionVisits, ViolationEvents, AccessRestorations | all | via the attempt | own attempts |
| IntegrityReports | all | tests in own modules | **never** |

Block predicates (`AFTER INSERT/UPDATE`, `BEFORE UPDATE/DELETE`) stop writes into rows the caller
does not own, e.g. a teacher inserting a test into another teacher's module fails with error 33504.
Attempts and violation events can be deleted only by `System`.

`ModuleStudents` has no policy: it contains identifiers only and is read by the predicates.
Identity tables (`AspNet*`), `RefreshTokens` and `AuditLogs` are not under RLS because login and
token refresh happen before the user is known; they are protected by layer 1 and layer 3.

## Question bank (RowLevelSecurityV3, BE10)
| Table | Admin | System | Teacher |
|---|---|---|---|
| QuestionBankCategories | read | all | read: own, or inside a subtree shared with them (`BankShares.CategoryPath` prefix); write: owner only |
| BankShares | read | all | read: shares they own or receive; write: owner only |
| BankQuestions | read | all (delete: System only) | read like the category; write: owner or an **Editor** share covering the category |
| BankQuestionVersions | read | all | read like the question; insert like the question; **update/delete: System only** (versions are immutable) |
| BankQuestionTags | read | all | like the question |
| TestDrawRules | like `Tests` (V1) | | |

Students have no bank access at all: a drawn question reaches an attempt as a copy in `Questions`, so the V1 rules
apply to it. Shares are stored with the category path (`/id/id/…/`) and rebased when a category moves, so the
predicates compare paths with `LIKE path + '%'` and never walk the tree. Enum columns are stored as strings
(`BankShares.Role = 'Editor'`).

## Sessions, networks, overrides, accommodations (RowLevelSecurityV4, BE12)
| Table | Admin / System | Teacher | Student |
|---|---|---|---|
| ExamSessions | all | read/write sessions of their own tests (`fn_TestContentRead/Write`) | read sessions of tests assigned to them |
| TestAllowedNetworks | all | read/write like the test | read like the test (the network check runs as the student) |
| ExamSessionParticipants | all (delete: System only) | rows of their own tests (`fn_AttemptRow`) | own rows only |
| TestOverrides | all | read/write overrides of their own tests | read: own override or their group's |
| StudentAccommodations | all; **write: Admin/System only** (`fn_AdminWrite`) | read: students of their modules | read: own row |
| NamedNetworks | no predicate: names and ranges are not personal; only Admin endpoints change them | | |

The accommodation **note** is readable by teachers at row level but no teacher or student API returns it (only the
numbers and the "+50 % time" label); see "Answer keys" below for why columns are protected by the API.

## Co-teachers, gradebook, appeals, documents (RowLevelSecurityV5, BE13)
The V1–V4 functions are schema-bound and frozen, so V5 adds collaborator-aware `*V5` functions and switches every
existing predicate to them with `ALTER FILTER/BLOCK PREDICATE` (the migration's Down switches back and drops them).

| Table | Admin / System | Teacher (owner or collaborator) | Student |
|---|---|---|---|
| Modules | all | read: owner and every collaborator; **write: owner only** (`fn_ModuleWrite` unchanged) | assigned modules |
| Tests, Questions, QuestionOptions, TestDrawRules, ExamSessions, TestAllowedNetworks, TestOverrides | all | read: any role; write: owner or **Editor** | as before |
| Attempts and children, ExamSessionParticipants, TestStudentOverrides, IntegrityReports | all | any role (monitoring = Editor and grading = Grader both update attempts; the API checks the exact permission) | own rows |
| StudentAccommodations | all; write Admin/System | read: students of modules where they have a role | own row |
| ModuleCollaborators | write: Admin/System | write: owner only; **no filter** (identifiers only, like `ModuleStudents`, read by the predicates themselves) | — |
| GradebookItems | all | read: any role; write: owner or **Grader** | read (published items are filtered by the API) |
| GradeAdjustments | all | read: any role; write: owner or Grader | own row |
| Appeals | all (delete: System only) | read: any role; update: owner or Grader | read own; insert own |
| IssuedDocuments | all; update/delete: **System only** (30-day retention clears the PDF) | read/insert: any role | — |

Academic years, semesters and grading scales are reference data without personal information and stay outside the
policy (only Admin endpoints change them).

## Notifications and compliance (RowLevelSecurityV6, BE14)

| Table | Read | Insert | Update | Delete |
|---|---|---|---|---|
| `OutboxMessages` | System | anyone (written in the same transaction as the change) | System | System |
| `Notifications` | owner, System | System (dispatcher) | owner (mark read), System | System (retention, erasure) |
| `NotificationPreferences` | owner, System | owner | owner | owner, System |
| `NotificationDeliveries` | System | System | System | System |
| `ConsentRecords` | owner, Admin, System | owner | System | System |
| `DataRequests` | owner, Admin, System | owner, Admin | owner (one-time download), Admin | System |

New functions `fn_OwnRow(@UserId)` and `fn_OwnOrAdminRow(@UserId)`. `SystemSettings`, `FeatureFlags` and
`LegalDocuments` contain no personal data and stay outside the policy (Admin-only API).

## AI quality reports and essay suggestions (RowLevelSecurityV7, BE15)

| Table | Read | Insert | Update | Delete |
|---|---|---|---|---|
| `QualityReports` | the test's teachers (owner, collaborators), Admin, System | System (AI result applier) | System | System |
| `EssaySuggestions` | the test's teachers, Admin, System | System (AI result applier) | owner or Grader of the test (accept), System | System |

Uses the existing `fn_TeacherOfTestV5`, `fn_TestGradeWrite` and `fn_SystemOnly`; no new functions.

## Guardian consents (RowLevelSecurityV8, BE16)

| Table | Read | Insert | Update | Delete |
|---|---|---|---|---|
| `GuardianConsents` | the student themself, Admin, System (`fn_OwnOrAdminRow`) | Admin, System (`fn_AdminWrite`) | Admin, System | Admin, System |

Teachers cannot read the table at all; they see only the derived `canSignIn` flag of a module student
(`AspNetUsers.IsMinor` / `GuardianConsentOnFile`, denormalised so the login check needs no System session).

## Answer keys are never sent to students
RLS filters **rows**, not columns. Answer secrecy (`Questions.AnswerKeyJson`,
`QuestionOptions.IsCorrect`) is enforced by the student API, which projects dedicated DTOs that do
not contain those columns (backend prompt 05, covered by tests). Column-level `DENY` is not used
because a single application login serves all roles; a separate student login would double the
connection pools for little gain.

## Changing the policy
`RowLevelSecurityV1` is **frozen** — the `InitialCreate` migration depends on its exact text. Add
`RowLevelSecurityV2` and a new migration that drops the V1 objects and creates V2. The same holds for V2
(`TestOverrides`), V3 (`QuestionBank`), V4 (sessions, networks, overrides, accommodations) and V5 (co-teachers,
gradebook, appeals, documents): each version is frozen once its migration exists.

## Raw SQL
Only `FromSql`, `SqlQuery` and `ExecuteSql` with interpolated parameters are allowed.
`RawSqlUsageTests` fails the build if `FromSqlRaw`, `SqlQueryRaw` or `ExecuteSqlRaw` appears in `src/`.
