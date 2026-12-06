namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>
/// Legal &amp; privacy compliance (BE16, spec §14 #17) in the row-level security policy:
/// <list type="bullet">
/// <item><c>GuardianConsents</c>: read by the student it concerns and the Admin; written only by the Admin (System for
/// erasure). Teachers never see it — they only see whether a student can sign in.</item>
/// </list>
/// FROZEN once applied: change the policy with a V9 and a new migration.
/// </summary>
internal static class RowLevelSecurityV8
{
    private const string Policy = "[Security].[ApecShieldAccessPolicy]";

    /// <summary>(table, predicate kind incl. operation, function call).</summary>
    private static readonly (string Table, string Kind, string Function)[] Added =
    [
        ("GuardianConsents", "FILTER", "fn_OwnOrAdminRow]([StudentId])"),
        ("GuardianConsents", "BLOCK AFTER INSERT", "fn_AdminWrite]([StudentId])"),
        ("GuardianConsents", "BLOCK BEFORE UPDATE", "fn_AdminWrite]([StudentId])"),
        ("GuardianConsents", "BLOCK AFTER UPDATE", "fn_AdminWrite]([StudentId])"),
        ("GuardianConsents", "BLOCK BEFORE DELETE", "fn_AdminWrite]([StudentId])"),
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
