namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>
/// Adds the per-student test overrides (BE06) to the row-level security policy of
/// <see cref="RowLevelSecurityV1"/>: a student sees their own rows, a teacher the rows of tests in
/// modules they own, Admin and System everything.
/// </summary>
internal static class RowLevelSecurityV2
{
    public static readonly IReadOnlyList<string> Up =
    [
        """
        ALTER SECURITY POLICY [Security].[ApecShieldAccessPolicy]
            ADD FILTER PREDICATE [Security].[fn_AttemptRow]([TestId], [StudentId]) ON [dbo].[TestStudentOverrides],
            ADD BLOCK PREDICATE [Security].[fn_AttemptRow]([TestId], [StudentId]) ON [dbo].[TestStudentOverrides] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_AttemptRow]([TestId], [StudentId]) ON [dbo].[TestStudentOverrides] AFTER UPDATE;
        """,
    ];

    public static readonly IReadOnlyList<string> Down =
    [
        """
        ALTER SECURITY POLICY [Security].[ApecShieldAccessPolicy]
            DROP FILTER PREDICATE ON [dbo].[TestStudentOverrides],
            DROP BLOCK PREDICATE ON [dbo].[TestStudentOverrides] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[TestStudentOverrides] AFTER UPDATE;
        """,
    ];
}
