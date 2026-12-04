namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>
/// Classroom sessions, networks, accommodations and overrides (BE12) in the row-level security policy of
/// <see cref="RowLevelSecurityV1"/>.
/// <list type="bullet">
/// <item><c>ExamSessions</c>, <c>TestAllowedNetworks</c>: read like the test's content (owner teacher, students of the
/// module, Admin, System); written by the owner teacher or System.</item>
/// <item><c>ExamSessionParticipants</c>: like attempts — the student's own rows, the owner teacher, Admin, System.</item>
/// <item><c>TestOverrides</c>: the owner teacher, Admin and System; a student only the rows that concern them (their own
/// or their group's), never another student's reason; written by the owner teacher or System.</item>
/// <item><c>StudentAccommodations</c>: Admin and System; the student themself; a teacher only for students assigned to
/// one of their modules. Written by Admin or System only.</item>
/// </list>
/// <c>NamedNetworks</c> are reference data without personal information and are not under the policy.
/// FROZEN once applied: change the policy with a V5 and a new migration.
/// </summary>
internal static class RowLevelSecurityV4
{
    private const string Role = "CAST(SESSION_CONTEXT(N'Role') AS nvarchar(16))";
    private const string UserId = "CAST(SESSION_CONTEXT(N'UserId') AS uniqueidentifier)";

    public static IReadOnlyList<string> Up { get; } =
    [
        $"""
        CREATE FUNCTION [Security].[fn_TestOverrideRead](@TestId uniqueidentifier, @StudentId uniqueidentifier, @GroupId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Student' AND (@StudentId = {UserId} OR EXISTS (
                      SELECT 1 FROM [dbo].[StudentGroupMembers] AS gm
                      WHERE gm.[GroupId] = @GroupId AND gm.[StudentId] = {UserId})))
               OR ({Role} = N'Teacher' AND EXISTS (
                      SELECT 1 FROM [dbo].[Tests] AS t
                      INNER JOIN [dbo].[Modules] AS m ON m.[Id] = t.[ModuleId]
                      WHERE t.[Id] = @TestId AND m.[OwnerTeacherId] = {UserId}));
        """,
        $"""
        CREATE FUNCTION [Security].[fn_AccommodationRead](@StudentId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Student' AND @StudentId = {UserId})
               OR ({Role} = N'Teacher' AND EXISTS (
                      SELECT 1 FROM [dbo].[ModuleStudents] AS ms
                      INNER JOIN [dbo].[Modules] AS m ON m.[Id] = ms.[ModuleId]
                      WHERE ms.[StudentId] = @StudentId AND m.[OwnerTeacherId] = {UserId}));
        """,
        $"""
        CREATE FUNCTION [Security].[fn_AdminWrite](@Id uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed WHERE {Role} IN (N'Admin', N'System') AND @Id IS NOT NULL;
        """,
        """
        ALTER SECURITY POLICY [Security].[ApecShieldAccessPolicy]
            ADD FILTER PREDICATE [Security].[fn_TestContentRead]([TestId]) ON [dbo].[ExamSessions],
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[ExamSessions] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[ExamSessions] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[ExamSessions] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[ExamSessions] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_TestContentRead]([TestId]) ON [dbo].[TestAllowedNetworks],
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestAllowedNetworks] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestAllowedNetworks] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestAllowedNetworks] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_AttemptRow]([TestId], [StudentId]) ON [dbo].[ExamSessionParticipants],
            ADD BLOCK PREDICATE [Security].[fn_AttemptRow]([TestId], [StudentId]) ON [dbo].[ExamSessionParticipants] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_AttemptRow]([TestId], [StudentId]) ON [dbo].[ExamSessionParticipants] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_AttemptRow]([TestId], [StudentId]) ON [dbo].[ExamSessionParticipants] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_SystemOnly]([SessionId]) ON [dbo].[ExamSessionParticipants] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_TestOverrideRead]([TestId], [StudentId], [GroupId]) ON [dbo].[TestOverrides],
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestOverrides] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestOverrides] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestOverrides] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestOverrides] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_AccommodationRead]([StudentId]) ON [dbo].[StudentAccommodations],
            ADD BLOCK PREDICATE [Security].[fn_AdminWrite]([StudentId]) ON [dbo].[StudentAccommodations] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_AdminWrite]([StudentId]) ON [dbo].[StudentAccommodations] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_AdminWrite]([StudentId]) ON [dbo].[StudentAccommodations] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_AdminWrite]([StudentId]) ON [dbo].[StudentAccommodations] BEFORE DELETE;
        """,
    ];

    public static IReadOnlyList<string> Down { get; } =
    [
        """
        ALTER SECURITY POLICY [Security].[ApecShieldAccessPolicy]
            DROP FILTER PREDICATE ON [dbo].[ExamSessions],
            DROP BLOCK PREDICATE ON [dbo].[ExamSessions] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[ExamSessions] AFTER UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[ExamSessions] BEFORE UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[ExamSessions] BEFORE DELETE,
            DROP FILTER PREDICATE ON [dbo].[TestAllowedNetworks],
            DROP BLOCK PREDICATE ON [dbo].[TestAllowedNetworks] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[TestAllowedNetworks] AFTER UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[TestAllowedNetworks] BEFORE DELETE,
            DROP FILTER PREDICATE ON [dbo].[ExamSessionParticipants],
            DROP BLOCK PREDICATE ON [dbo].[ExamSessionParticipants] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[ExamSessionParticipants] AFTER UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[ExamSessionParticipants] BEFORE UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[ExamSessionParticipants] BEFORE DELETE,
            DROP FILTER PREDICATE ON [dbo].[TestOverrides],
            DROP BLOCK PREDICATE ON [dbo].[TestOverrides] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[TestOverrides] AFTER UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[TestOverrides] BEFORE UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[TestOverrides] BEFORE DELETE,
            DROP FILTER PREDICATE ON [dbo].[StudentAccommodations],
            DROP BLOCK PREDICATE ON [dbo].[StudentAccommodations] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[StudentAccommodations] AFTER UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[StudentAccommodations] BEFORE UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[StudentAccommodations] BEFORE DELETE;
        """,
        "DROP FUNCTION IF EXISTS [Security].[fn_AdminWrite];",
        "DROP FUNCTION IF EXISTS [Security].[fn_AccommodationRead];",
        "DROP FUNCTION IF EXISTS [Security].[fn_TestOverrideRead];",
    ];
}
