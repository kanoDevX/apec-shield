namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>
/// AI gateway extensions (BE15, F21–F24) in the row-level security policy:
/// <list type="bullet">
/// <item><c>QualityReports</c>: read by the test's teachers (owner, collaborators) and Admin; written only by System (the
/// AI result applier); never changed afterwards.</item>
/// <item><c>EssaySuggestions</c>: read by the test's teachers and Admin; inserted and deleted by System only; updated
/// (accepted) only by those who may grade the test (owner or Grader collaborator).</item>
/// </list>
/// FROZEN once applied: change the policy with a V8 and a new migration.
/// </summary>
internal static class RowLevelSecurityV7
{
    private const string Policy = "[Security].[ApecShieldAccessPolicy]";

    /// <summary>(table, predicate kind incl. operation, function call).</summary>
    private static readonly (string Table, string Kind, string Function)[] Added =
    [
        ("QualityReports", "FILTER", "fn_TeacherOfTestV5]([TestId])"),
        ("QualityReports", "BLOCK AFTER INSERT", "fn_SystemOnly]([Id])"),
        ("QualityReports", "BLOCK BEFORE UPDATE", "fn_SystemOnly]([Id])"),
        ("QualityReports", "BLOCK BEFORE DELETE", "fn_SystemOnly]([Id])"),
        ("EssaySuggestions", "FILTER", "fn_TeacherOfTestV5]([TestId])"),
        ("EssaySuggestions", "BLOCK AFTER INSERT", "fn_SystemOnly]([Id])"),
        ("EssaySuggestions", "BLOCK BEFORE UPDATE", "fn_TestGradeWrite]([TestId])"),
        ("EssaySuggestions", "BLOCK AFTER UPDATE", "fn_TestGradeWrite]([TestId])"),
        ("EssaySuggestions", "BLOCK BEFORE DELETE", "fn_SystemOnly]([Id])"),
    ];

    public static IReadOnlyList<string> Up { get; } =
    [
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
    ];

    private static string Predicate(string kind) => kind.StartsWith("FILTER", StringComparison.Ordinal) ? "FILTER PREDICATE" : "BLOCK PREDICATE";

    private static string Operation(string kind) => kind.StartsWith("BLOCK ", StringComparison.Ordinal) ? " " + kind["BLOCK ".Length..] : string.Empty;
}
