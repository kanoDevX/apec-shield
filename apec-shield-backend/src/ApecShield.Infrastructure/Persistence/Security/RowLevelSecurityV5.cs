namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>
/// Co-teachers (BE13, F15), gradebook, appeals and issued documents in the row-level security policy.
/// <para>
/// The V1–V4 functions are schema-bound and frozen, so V5 creates collaborator-aware <c>*V5</c> functions and switches
/// every existing predicate to them with <c>ALTER FILTER/BLOCK PREDICATE</c> (Down switches back):
/// </para>
/// <list type="bullet">
/// <item>Reading a module and everything in it: the owner, any collaborator (Editor, Grader, Viewer), the module's
/// students (content only), Admin and System.</item>
/// <item>Writing content (tests, questions, options, sessions, networks, overrides, draw rules): the owner or an Editor.</item>
/// <item>Attempts and their children: any collaborator reads; writes are allowed to any collaborator because monitoring
/// (Editor) and grading (Grader) both update attempts. The exact permission is enforced by the API filter.</item>
/// <item>Module rows themselves stay owner / Admin only (<c>fn_ModuleWrite</c> is unchanged).</item>
/// </list>
/// New tables: <c>ModuleCollaborators</c> (identifiers only, read like <c>ModuleStudents</c> without a filter so the
/// predicates can use it; written by the owner, Admin or System), <c>GradebookItems</c> (read like module content; written
/// by the owner or a Grader), <c>GradeAdjustments</c> (the student's own row, teachers of the module, Admin; written by
/// the owner or a Grader), <c>Appeals</c> (the student's own, teachers of the module, Admin; inserted by the student,
/// resolved by the owner or a Grader; deleted by System only) and <c>IssuedDocuments</c> (teachers of the module, Admin,
/// System; the content is cleared by System retention only). Academic years, semesters and grading scales are reference
/// data without personal information and stay outside the policy.
/// FROZEN once applied: change the policy with a V6 and a new migration.
/// </summary>
internal static class RowLevelSecurityV5
{
    private const string Role = "CAST(SESSION_CONTEXT(N'Role') AS nvarchar(16))";
    private const string UserId = "CAST(SESSION_CONTEXT(N'UserId') AS uniqueidentifier)";
    private const string Policy = "[Security].[ApecShieldAccessPolicy]";

    /// <summary>Teacher is the owner of <c>@ModuleId</c> or one of its collaborators with a role in <paramref name="roles"/> (any role when empty).</summary>
    private static string TeacherOf(string moduleId, string roles = "")
    {
        var roleFilter = roles.Length == 0 ? string.Empty : $" AND c.[Role] IN ({roles})";
        return $"""
            ({Role} = N'Teacher' AND (EXISTS (
                      SELECT 1 FROM [dbo].[Modules] AS m WHERE m.[Id] = {moduleId} AND m.[OwnerTeacherId] = {UserId})
                   OR EXISTS (
                      SELECT 1 FROM [dbo].[ModuleCollaborators] AS c
                      WHERE c.[ModuleId] = {moduleId} AND c.[TeacherId] = {UserId}{roleFilter})))
            """;
    }

    private static string StudentOf(string moduleId) => $"""
        ({Role} = N'Student' AND EXISTS (
                      SELECT 1 FROM [dbo].[ModuleStudents] AS ms
                      WHERE ms.[ModuleId] = {moduleId} AND ms.[StudentId] = {UserId}))
        """;

    private static string ModuleOfTest(string testId) => $"(SELECT t.[ModuleId] FROM [dbo].[Tests] AS t WHERE t.[Id] = {testId})";

    private static readonly string[] Functions =
    [
        $"""
        CREATE FUNCTION [Security].[fn_ModuleReadV5](@ModuleId uniqueidentifier, @OwnerTeacherId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Teacher' AND @OwnerTeacherId = {UserId})
               OR ({Role} = N'Teacher' AND EXISTS (
                      SELECT 1 FROM [dbo].[ModuleCollaborators] AS c
                      WHERE c.[ModuleId] = @ModuleId AND c.[TeacherId] = {UserId}))
               OR {StudentOf("@ModuleId")};
        """,
        $"""
        CREATE FUNCTION [Security].[fn_ModuleContentReadV5](@ModuleId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System') OR {TeacherOf("@ModuleId")} OR {StudentOf("@ModuleId")};
        """,
        $"""
        CREATE FUNCTION [Security].[fn_ModuleContentWriteV5](@ModuleId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} = N'System' OR {TeacherOf("@ModuleId", "'Editor'")};
        """,
        """
        CREATE FUNCTION [Security].[fn_TestContentReadV5](@TestId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[Tests] AS t
            CROSS APPLY [Security].[fn_ModuleContentReadV5](t.[ModuleId])
            WHERE t.[Id] = @TestId;
        """,
        """
        CREATE FUNCTION [Security].[fn_TestContentWriteV5](@TestId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[Tests] AS t
            CROSS APPLY [Security].[fn_ModuleContentWriteV5](t.[ModuleId])
            WHERE t.[Id] = @TestId;
        """,
        """
        CREATE FUNCTION [Security].[fn_QuestionContentReadV5](@QuestionId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[Questions] AS q
            INNER JOIN [dbo].[Tests] AS t ON t.[Id] = q.[TestId]
            CROSS APPLY [Security].[fn_ModuleContentReadV5](t.[ModuleId])
            WHERE q.[Id] = @QuestionId;
        """,
        """
        CREATE FUNCTION [Security].[fn_QuestionContentWriteV5](@QuestionId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[Questions] AS q
            INNER JOIN [dbo].[Tests] AS t ON t.[Id] = q.[TestId]
            CROSS APPLY [Security].[fn_ModuleContentWriteV5](t.[ModuleId])
            WHERE q.[Id] = @QuestionId;
        """,
        $"""
        CREATE FUNCTION [Security].[fn_AttemptRowV5](@TestId uniqueidentifier, @StudentId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Student' AND @StudentId = {UserId})
               OR {TeacherOf(ModuleOfTest("@TestId"))};
        """,
        """
        CREATE FUNCTION [Security].[fn_AttemptChildV5](@AttemptId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[Attempts] AS a
            CROSS APPLY [Security].[fn_AttemptRowV5](a.[TestId], a.[StudentId])
            WHERE a.[Id] = @AttemptId;
        """,
        $"""
        CREATE FUNCTION [Security].[fn_TeacherOfTestV5](@TestId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System') OR {TeacherOf(ModuleOfTest("@TestId"))};
        """,
        $"""
        CREATE FUNCTION [Security].[fn_TestOverrideReadV5](@TestId uniqueidentifier, @StudentId uniqueidentifier, @GroupId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Student' AND (@StudentId = {UserId} OR EXISTS (
                      SELECT 1 FROM [dbo].[StudentGroupMembers] AS gm
                      WHERE gm.[GroupId] = @GroupId AND gm.[StudentId] = {UserId})))
               OR {TeacherOf(ModuleOfTest("@TestId"))};
        """,
        $"""
        CREATE FUNCTION [Security].[fn_AccommodationReadV5](@StudentId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Student' AND @StudentId = {UserId})
               OR ({Role} = N'Teacher' AND EXISTS (
                      SELECT 1 FROM [dbo].[ModuleStudents] AS ms
                      INNER JOIN [dbo].[Modules] AS m ON m.[Id] = ms.[ModuleId]
                      WHERE ms.[StudentId] = @StudentId AND (m.[OwnerTeacherId] = {UserId} OR EXISTS (
                          SELECT 1 FROM [dbo].[ModuleCollaborators] AS c
                          WHERE c.[ModuleId] = m.[Id] AND c.[TeacherId] = {UserId}))));
        """,

        // New tables.
        $"""
        CREATE FUNCTION [Security].[fn_ModuleOwnerWrite](@ModuleId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Teacher' AND EXISTS (
                      SELECT 1 FROM [dbo].[Modules] AS m WHERE m.[Id] = @ModuleId AND m.[OwnerTeacherId] = {UserId}));
        """,
        $"""
        CREATE FUNCTION [Security].[fn_ModuleGradeWrite](@ModuleId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} = N'System' OR {TeacherOf("@ModuleId", "'Grader'")};
        """,
        $"""
        CREATE FUNCTION [Security].[fn_TestGradeWrite](@TestId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} = N'System' OR {TeacherOf(ModuleOfTest("@TestId"), "'Grader'")};
        """,
        $"""
        CREATE FUNCTION [Security].[fn_GradeRowRead](@ModuleId uniqueidentifier, @StudentId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Student' AND @StudentId = {UserId})
               OR {TeacherOf("@ModuleId")};
        """,
        $"""
        CREATE FUNCTION [Security].[fn_AppealInsert](@TestId uniqueidentifier, @StudentId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} = N'System'
               OR ({Role} = N'Student' AND @StudentId = {UserId})
               OR {TeacherOf(ModuleOfTest("@TestId"), "'Grader'")};
        """,
        $"""
        CREATE FUNCTION [Security].[fn_ModuleTeacherRead](@ModuleId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System') OR {TeacherOf("@ModuleId")};
        """,
    ];

    // Declared before the lists that use it: static initialisers run in text order.
    private static readonly string[] Writes = ["AFTER INSERT", "AFTER UPDATE", "BEFORE UPDATE", "BEFORE DELETE"];

    /// <summary>(table, predicate kind incl. operation, V1–V4 function call, V5 function call).</summary>
    private static readonly (string Table, string Kind, string Old, string New)[] Switches =
    [
        ("Modules", "FILTER", "fn_ModuleRead]([Id], [OwnerTeacherId])", "fn_ModuleReadV5]([Id], [OwnerTeacherId])"),
        .. Content("Tests", "fn_ModuleContentRead", "fn_ModuleContentWrite", "[ModuleId]", Writes),
        .. Content("Questions", "fn_TestContentRead", "fn_TestContentWrite", "[TestId]", Writes),
        .. Content("QuestionOptions", "fn_QuestionContentRead", "fn_QuestionContentWrite", "[QuestionId]", Writes),
        .. Content("TestDrawRules", "fn_TestContentRead", "fn_TestContentWrite", "[TestId]", Writes),
        .. Content("ExamSessions", "fn_TestContentRead", "fn_TestContentWrite", "[TestId]", Writes),
        .. Content("TestAllowedNetworks", "fn_TestContentRead", "fn_TestContentWrite", "[TestId]",
            ["AFTER INSERT", "AFTER UPDATE", "BEFORE DELETE"]),
        .. Content("TestOverrides", "fn_TestOverrideRead", "fn_TestContentWrite", "[TestId]", Writes, "[TestId], [StudentId], [GroupId]"),
        .. Content("Attempts", "fn_AttemptRow", "fn_AttemptRow", "[TestId], [StudentId]", ["AFTER INSERT", "AFTER UPDATE"]),
        .. Content("TestStudentOverrides", "fn_AttemptRow", "fn_AttemptRow", "[TestId], [StudentId]", ["AFTER INSERT", "AFTER UPDATE"]),
        .. Content("ExamSessionParticipants", "fn_AttemptRow", "fn_AttemptRow", "[TestId], [StudentId]",
            ["AFTER INSERT", "AFTER UPDATE", "BEFORE UPDATE"]),
        .. Content("AttemptQuestions", "fn_AttemptChild", "fn_AttemptChild", "[AttemptId]", ["AFTER INSERT", "AFTER UPDATE"]),
        .. Content("QuestionVisits", "fn_AttemptChild", "fn_AttemptChild", "[AttemptId]", ["AFTER INSERT", "AFTER UPDATE"]),
        .. Content("ViolationEvents", "fn_AttemptChild", "fn_AttemptChild", "[AttemptId]", ["AFTER INSERT"]),
        .. Content("AccessRestorations", "fn_AttemptChild", "fn_AttemptChild", "[AttemptId]", ["AFTER INSERT"]),
        .. Content("IntegrityReports", "fn_TeacherOfTest", "fn_TeacherOfTest", "[TestId]", ["AFTER INSERT", "AFTER UPDATE"]),
        ("StudentAccommodations", "FILTER", "fn_AccommodationRead]([StudentId])", "fn_AccommodationReadV5]([StudentId])"),
    ];

    /// <summary>(table, predicate kind incl. operation, function call) of the BE13 tables.</summary>
    private static readonly (string Table, string Kind, string Function)[] Added =
    [
        ("ModuleCollaborators", "BLOCK AFTER INSERT", "fn_ModuleOwnerWrite]([ModuleId])"),
        ("ModuleCollaborators", "BLOCK AFTER UPDATE", "fn_ModuleOwnerWrite]([ModuleId])"),
        ("ModuleCollaborators", "BLOCK BEFORE UPDATE", "fn_ModuleOwnerWrite]([ModuleId])"),
        ("ModuleCollaborators", "BLOCK BEFORE DELETE", "fn_ModuleOwnerWrite]([ModuleId])"),
        ("GradebookItems", "FILTER", "fn_ModuleContentReadV5]([ModuleId])"),
        ("GradebookItems", "BLOCK AFTER INSERT", "fn_ModuleGradeWrite]([ModuleId])"),
        ("GradebookItems", "BLOCK AFTER UPDATE", "fn_ModuleGradeWrite]([ModuleId])"),
        ("GradebookItems", "BLOCK BEFORE UPDATE", "fn_ModuleGradeWrite]([ModuleId])"),
        ("GradebookItems", "BLOCK BEFORE DELETE", "fn_ModuleGradeWrite]([ModuleId])"),
        ("GradeAdjustments", "FILTER", "fn_GradeRowRead]([ModuleId], [StudentId])"),
        ("GradeAdjustments", "BLOCK AFTER INSERT", "fn_ModuleGradeWrite]([ModuleId])"),
        ("GradeAdjustments", "BLOCK AFTER UPDATE", "fn_ModuleGradeWrite]([ModuleId])"),
        ("GradeAdjustments", "BLOCK BEFORE UPDATE", "fn_ModuleGradeWrite]([ModuleId])"),
        ("GradeAdjustments", "BLOCK BEFORE DELETE", "fn_ModuleGradeWrite]([ModuleId])"),
        ("Appeals", "FILTER", "fn_AttemptRowV5]([TestId], [StudentId])"),
        ("Appeals", "BLOCK AFTER INSERT", "fn_AppealInsert]([TestId], [StudentId])"),
        ("Appeals", "BLOCK AFTER UPDATE", "fn_TestGradeWrite]([TestId])"),
        ("Appeals", "BLOCK BEFORE UPDATE", "fn_TestGradeWrite]([TestId])"),
        ("Appeals", "BLOCK BEFORE DELETE", "fn_SystemOnly]([Id])"),
        ("IssuedDocuments", "FILTER", "fn_ModuleTeacherRead]([ModuleId])"),
        ("IssuedDocuments", "BLOCK AFTER INSERT", "fn_ModuleTeacherRead]([ModuleId])"),
        ("IssuedDocuments", "BLOCK BEFORE UPDATE", "fn_SystemOnly]([Id])"),
        ("IssuedDocuments", "BLOCK BEFORE DELETE", "fn_SystemOnly]([Id])"),
    ];

    public static IReadOnlyList<string> Up { get; } =
    [
        .. Functions,
        $"""
        ALTER SECURITY POLICY {Policy}
        {string.Join(",\n", Switches.Select(s => $"    ALTER {Predicate(s.Kind)} [Security].[{s.New} ON [dbo].[{s.Table}]{Operation(s.Kind)}"))};
        """,
        $"""
        ALTER SECURITY POLICY {Policy}
        {string.Join(",\n", Added.Select(a => $"    ADD {Predicate(a.Kind)} [Security].[{a.Function} ON [dbo].[{a.Table}]{Operation(a.Kind)}"))};
        """,
    ];

    public static IReadOnlyList<string> Down { get; } =
    [
        $"""
        ALTER SECURITY POLICY {Policy}
        {string.Join(",\n", Added.Select(a => $"    DROP {Predicate(a.Kind)} ON [dbo].[{a.Table}]{Operation(a.Kind)}"))};
        """,
        $"""
        ALTER SECURITY POLICY {Policy}
        {string.Join(",\n", Switches.Select(s => $"    ALTER {Predicate(s.Kind)} [Security].[{s.Old} ON [dbo].[{s.Table}]{Operation(s.Kind)}"))};
        """,
        .. Enumerable.Reverse(Functions).Select(f => $"DROP FUNCTION IF EXISTS {FunctionName(f)};"),
    ];

    private static IEnumerable<(string Table, string Kind, string Old, string New)> Content(string table, string read, string write,
        string writeColumns, IEnumerable<string> operations, string? readColumns = null)
    {
        var columns = readColumns ?? writeColumns;
        yield return (table, "FILTER", $"{read}]({columns})", $"{read}V5]({columns})");
        foreach (var operation in operations)
        {
            yield return (table, $"BLOCK {operation}", $"{write}]({writeColumns})", $"{write}V5]({writeColumns})");
        }
    }

    private static string Predicate(string kind) => kind.StartsWith("FILTER", StringComparison.Ordinal) ? "FILTER PREDICATE" : "BLOCK PREDICATE";

    private static string Operation(string kind) => kind.StartsWith("BLOCK ", StringComparison.Ordinal) ? " " + kind["BLOCK ".Length..] : string.Empty;

    private static string FunctionName(string createStatement)
    {
        var start = createStatement.IndexOf("[Security].", StringComparison.Ordinal);
        var end = createStatement.IndexOf('(', start);
        return createStatement[start..end];
    }
}
