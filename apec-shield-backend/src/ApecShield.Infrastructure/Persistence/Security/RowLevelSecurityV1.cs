namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>
/// SQL Server row-level security, version 1 — applied by the <c>InitialCreate</c> migration.
/// <para>
/// FROZEN: migrations that already ran depend on this exact text. To change the policy, add a
/// <c>RowLevelSecurityV2</c> and a new migration that drops V1 objects and creates V2.
/// </para>
/// <para>
/// The policy is defense in depth behind the application's ownership checks:
/// Admin and System see everything; a Teacher sees modules they own and everything inside them;
/// a Student sees modules they are assigned to, the tests and questions in them, and only their
/// own attempts. Without a session context (anonymous) no protected row is visible.
/// Column-level secrecy (answer keys, <c>IsCorrect</c>) is enforced by the student API, which projects
/// DTOs without those columns: RLS filters rows, not columns, and one application login serves all roles.
/// <c>ModuleStudents</c> has no policy (it holds identifiers only and is read by the predicates themselves).
/// </para>
/// </summary>
internal static class RowLevelSecurityV1
{
    private const string Role = "CAST(SESSION_CONTEXT(N'Role') AS nvarchar(16))";
    private const string UserId = "CAST(SESSION_CONTEXT(N'UserId') AS uniqueidentifier)";

    public static IReadOnlyList<string> Up { get; } =
    [
        // In production the schema is pre-created by deploy/sql/01_logins_and_roles.sql (owned by dbo, so the
        // migrator needs no IMPERSONATE). Locally (dbo connection) the migration creates it.
        "IF SCHEMA_ID(N'Security') IS NULL EXEC(N'CREATE SCHEMA [Security] AUTHORIZATION [dbo]');",

        // Modules: read.
        $"""
        CREATE FUNCTION [Security].[fn_ModuleRead](@ModuleId uniqueidentifier, @OwnerTeacherId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Teacher' AND @OwnerTeacherId = {UserId})
               OR ({Role} = N'Student' AND EXISTS (
                      SELECT 1 FROM [dbo].[ModuleStudents] AS ms
                      WHERE ms.[ModuleId] = @ModuleId AND ms.[StudentId] = {UserId}));
        """,

        // Modules: write (insert/update/delete) — owner teacher, Admin (ownership transfer), System.
        $"""
        CREATE FUNCTION [Security].[fn_ModuleWrite](@OwnerTeacherId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Teacher' AND @OwnerTeacherId = {UserId});
        """,

        // Content of a module (tests): read.
        $"""
        CREATE FUNCTION [Security].[fn_ModuleContentRead](@ModuleId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Teacher' AND EXISTS (
                      SELECT 1 FROM [dbo].[Modules] AS m
                      WHERE m.[Id] = @ModuleId AND m.[OwnerTeacherId] = {UserId}))
               OR ({Role} = N'Student' AND EXISTS (
                      SELECT 1 FROM [dbo].[ModuleStudents] AS ms
                      WHERE ms.[ModuleId] = @ModuleId AND ms.[StudentId] = {UserId}));
        """,

        // Content of a module: write — owner teacher or System. Admin is read-only for content.
        $"""
        CREATE FUNCTION [Security].[fn_ModuleContentWrite](@ModuleId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} = N'System'
               OR ({Role} = N'Teacher' AND EXISTS (
                      SELECT 1 FROM [dbo].[Modules] AS m
                      WHERE m.[Id] = @ModuleId AND m.[OwnerTeacherId] = {UserId}));
        """,

        // Questions (by test).
        """
        CREATE FUNCTION [Security].[fn_TestContentRead](@TestId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[Tests] AS t
            CROSS APPLY [Security].[fn_ModuleContentRead](t.[ModuleId])
            WHERE t.[Id] = @TestId;
        """,
        """
        CREATE FUNCTION [Security].[fn_TestContentWrite](@TestId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[Tests] AS t
            CROSS APPLY [Security].[fn_ModuleContentWrite](t.[ModuleId])
            WHERE t.[Id] = @TestId;
        """,

        // Question options (by question).
        """
        CREATE FUNCTION [Security].[fn_QuestionContentRead](@QuestionId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[Questions] AS q
            INNER JOIN [dbo].[Tests] AS t ON t.[Id] = q.[TestId]
            CROSS APPLY [Security].[fn_ModuleContentRead](t.[ModuleId])
            WHERE q.[Id] = @QuestionId;
        """,
        """
        CREATE FUNCTION [Security].[fn_QuestionContentWrite](@QuestionId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[Questions] AS q
            INNER JOIN [dbo].[Tests] AS t ON t.[Id] = q.[TestId]
            CROSS APPLY [Security].[fn_ModuleContentWrite](t.[ModuleId])
            WHERE q.[Id] = @QuestionId;
        """,

        // Attempts: student → own; teacher → attempts of tests in owned modules; Admin/System → all.
        $"""
        CREATE FUNCTION [Security].[fn_AttemptRow](@TestId uniqueidentifier, @StudentId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Student' AND @StudentId = {UserId})
               OR ({Role} = N'Teacher' AND EXISTS (
                      SELECT 1 FROM [dbo].[Tests] AS t
                      INNER JOIN [dbo].[Modules] AS m ON m.[Id] = t.[ModuleId]
                      WHERE t.[Id] = @TestId AND m.[OwnerTeacherId] = {UserId}));
        """,

        // Attempts are never deleted by users (voiding is a status); only System may delete.
        $"""
        CREATE FUNCTION [Security].[fn_SystemOnly](@Id uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed WHERE {Role} = N'System' AND @Id IS NOT NULL;
        """,

        // Children of an attempt (answers, visits, violations, restorations).
        """
        CREATE FUNCTION [Security].[fn_AttemptChild](@AttemptId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[Attempts] AS a
            CROSS APPLY [Security].[fn_AttemptRow](a.[TestId], a.[StudentId])
            WHERE a.[Id] = @AttemptId;
        """,

        // Integrity reports are for teachers of the test (and Admin/System); students never see them.
        $"""
        CREATE FUNCTION [Security].[fn_TeacherOfTest](@TestId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Teacher' AND EXISTS (
                      SELECT 1 FROM [dbo].[Tests] AS t
                      INNER JOIN [dbo].[Modules] AS m ON m.[Id] = t.[ModuleId]
                      WHERE t.[Id] = @TestId AND m.[OwnerTeacherId] = {UserId}));
        """,

        """
        CREATE SECURITY POLICY [Security].[ApecShieldAccessPolicy]
            ADD FILTER PREDICATE [Security].[fn_ModuleRead]([Id], [OwnerTeacherId]) ON [dbo].[Modules],
            ADD BLOCK PREDICATE [Security].[fn_ModuleWrite]([OwnerTeacherId]) ON [dbo].[Modules] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_ModuleWrite]([OwnerTeacherId]) ON [dbo].[Modules] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_ModuleWrite]([OwnerTeacherId]) ON [dbo].[Modules] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_ModuleWrite]([OwnerTeacherId]) ON [dbo].[Modules] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_ModuleContentRead]([ModuleId]) ON [dbo].[Tests],
            ADD BLOCK PREDICATE [Security].[fn_ModuleContentWrite]([ModuleId]) ON [dbo].[Tests] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_ModuleContentWrite]([ModuleId]) ON [dbo].[Tests] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_ModuleContentWrite]([ModuleId]) ON [dbo].[Tests] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_ModuleContentWrite]([ModuleId]) ON [dbo].[Tests] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_TestContentRead]([TestId]) ON [dbo].[Questions],
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[Questions] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[Questions] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[Questions] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[Questions] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_QuestionContentRead]([QuestionId]) ON [dbo].[QuestionOptions],
            ADD BLOCK PREDICATE [Security].[fn_QuestionContentWrite]([QuestionId]) ON [dbo].[QuestionOptions] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_QuestionContentWrite]([QuestionId]) ON [dbo].[QuestionOptions] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_QuestionContentWrite]([QuestionId]) ON [dbo].[QuestionOptions] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_QuestionContentWrite]([QuestionId]) ON [dbo].[QuestionOptions] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_AttemptRow]([TestId], [StudentId]) ON [dbo].[Attempts],
            ADD BLOCK PREDICATE [Security].[fn_AttemptRow]([TestId], [StudentId]) ON [dbo].[Attempts] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_AttemptRow]([TestId], [StudentId]) ON [dbo].[Attempts] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_SystemOnly]([Id]) ON [dbo].[Attempts] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_AttemptChild]([AttemptId]) ON [dbo].[AttemptQuestions],
            ADD BLOCK PREDICATE [Security].[fn_AttemptChild]([AttemptId]) ON [dbo].[AttemptQuestions] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_AttemptChild]([AttemptId]) ON [dbo].[AttemptQuestions] AFTER UPDATE,

            ADD FILTER PREDICATE [Security].[fn_AttemptChild]([AttemptId]) ON [dbo].[QuestionVisits],
            ADD BLOCK PREDICATE [Security].[fn_AttemptChild]([AttemptId]) ON [dbo].[QuestionVisits] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_AttemptChild]([AttemptId]) ON [dbo].[QuestionVisits] AFTER UPDATE,

            ADD FILTER PREDICATE [Security].[fn_AttemptChild]([AttemptId]) ON [dbo].[ViolationEvents],
            ADD BLOCK PREDICATE [Security].[fn_AttemptChild]([AttemptId]) ON [dbo].[ViolationEvents] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_SystemOnly]([Id]) ON [dbo].[ViolationEvents] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_SystemOnly]([Id]) ON [dbo].[ViolationEvents] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_AttemptChild]([AttemptId]) ON [dbo].[AccessRestorations],
            ADD BLOCK PREDICATE [Security].[fn_AttemptChild]([AttemptId]) ON [dbo].[AccessRestorations] AFTER INSERT,

            ADD FILTER PREDICATE [Security].[fn_TeacherOfTest]([TestId]) ON [dbo].[IntegrityReports],
            ADD BLOCK PREDICATE [Security].[fn_TeacherOfTest]([TestId]) ON [dbo].[IntegrityReports] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_TeacherOfTest]([TestId]) ON [dbo].[IntegrityReports] AFTER UPDATE
        WITH (STATE = ON, SCHEMABINDING = ON);
        """,
    ];

    public static IReadOnlyList<string> Down { get; } =
    [
        "DROP SECURITY POLICY IF EXISTS [Security].[ApecShieldAccessPolicy];",
        "DROP FUNCTION IF EXISTS [Security].[fn_TeacherOfTest];",
        "DROP FUNCTION IF EXISTS [Security].[fn_AttemptChild];",
        "DROP FUNCTION IF EXISTS [Security].[fn_SystemOnly];",
        "DROP FUNCTION IF EXISTS [Security].[fn_AttemptRow];",
        "DROP FUNCTION IF EXISTS [Security].[fn_QuestionContentWrite];",
        "DROP FUNCTION IF EXISTS [Security].[fn_QuestionContentRead];",
        "DROP FUNCTION IF EXISTS [Security].[fn_TestContentWrite];",
        "DROP FUNCTION IF EXISTS [Security].[fn_TestContentRead];",
        "DROP FUNCTION IF EXISTS [Security].[fn_ModuleContentWrite];",
        "DROP FUNCTION IF EXISTS [Security].[fn_ModuleContentRead];",
        "DROP FUNCTION IF EXISTS [Security].[fn_ModuleWrite];",
        "DROP FUNCTION IF EXISTS [Security].[fn_ModuleRead];",
        "DROP SCHEMA IF EXISTS [Security];",
    ];
}
