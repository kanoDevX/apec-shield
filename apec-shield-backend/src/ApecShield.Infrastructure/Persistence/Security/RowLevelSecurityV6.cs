namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>
/// Notifications and compliance (BE14, F16/F19) in the row-level security policy. Personal rows are the user's own:
/// <list type="bullet">
/// <item><c>Notifications</c>: read and marked read by the owner; created and deleted by System only (the outbox
/// dispatcher and retention).</item>
/// <item><c>NotificationPreferences</c>: the owner only (System for erasure).</item>
/// <item><c>NotificationDeliveries</c> and <c>OutboxMessages</c>: System only — except that any session may insert an
/// outbox message, because events are written in the same transaction as the change that raised them.</item>
/// <item><c>ConsentRecords</c>: read by the owner and Admin; inserted by the owner; never changed (System only).</item>
/// <item><c>DataRequests</c>: read and created by the owner or Admin; updated by the owner (one-time download) or Admin;
/// deleted by System only.</item>
/// </list>
/// System settings, feature flags and legal texts hold no personal data and stay outside the policy (Admin-only API).
/// FROZEN once applied: change the policy with a V7 and a new migration.
/// </summary>
internal static class RowLevelSecurityV6
{
    private const string Role = "CAST(SESSION_CONTEXT(N'Role') AS nvarchar(16))";
    private const string UserId = "CAST(SESSION_CONTEXT(N'UserId') AS uniqueidentifier)";
    private const string Policy = "[Security].[ApecShieldAccessPolicy]";

    private static readonly string[] Functions =
    [
        $"""
        CREATE FUNCTION [Security].[fn_OwnRow](@UserId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} = N'System' OR @UserId = {UserId};
        """,
        $"""
        CREATE FUNCTION [Security].[fn_OwnOrAdminRow](@UserId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System') OR @UserId = {UserId};
        """,
    ];

    /// <summary>(table, predicate kind incl. operation, function call).</summary>
    private static readonly (string Table, string Kind, string Function)[] Added =
    [
        ("OutboxMessages", "FILTER", "fn_SystemOnly]([Id])"),
        ("OutboxMessages", "BLOCK BEFORE UPDATE", "fn_SystemOnly]([Id])"),
        ("OutboxMessages", "BLOCK BEFORE DELETE", "fn_SystemOnly]([Id])"),
        ("Notifications", "FILTER", "fn_OwnRow]([UserId])"),
        ("Notifications", "BLOCK AFTER INSERT", "fn_SystemOnly]([Id])"),
        ("Notifications", "BLOCK BEFORE UPDATE", "fn_OwnRow]([UserId])"),
        ("Notifications", "BLOCK AFTER UPDATE", "fn_OwnRow]([UserId])"),
        ("Notifications", "BLOCK BEFORE DELETE", "fn_SystemOnly]([Id])"),
        ("NotificationPreferences", "FILTER", "fn_OwnRow]([UserId])"),
        ("NotificationPreferences", "BLOCK AFTER INSERT", "fn_OwnRow]([UserId])"),
        ("NotificationPreferences", "BLOCK BEFORE UPDATE", "fn_OwnRow]([UserId])"),
        ("NotificationPreferences", "BLOCK AFTER UPDATE", "fn_OwnRow]([UserId])"),
        ("NotificationPreferences", "BLOCK BEFORE DELETE", "fn_OwnRow]([UserId])"),
        ("NotificationDeliveries", "FILTER", "fn_SystemOnly]([UserId])"),
        ("NotificationDeliveries", "BLOCK AFTER INSERT", "fn_SystemOnly]([UserId])"),
        ("NotificationDeliveries", "BLOCK BEFORE UPDATE", "fn_SystemOnly]([UserId])"),
        ("NotificationDeliveries", "BLOCK BEFORE DELETE", "fn_SystemOnly]([UserId])"),
        ("ConsentRecords", "FILTER", "fn_OwnOrAdminRow]([UserId])"),
        ("ConsentRecords", "BLOCK AFTER INSERT", "fn_OwnRow]([UserId])"),
        ("ConsentRecords", "BLOCK BEFORE UPDATE", "fn_SystemOnly]([Id])"),
        ("ConsentRecords", "BLOCK BEFORE DELETE", "fn_SystemOnly]([Id])"),
        ("DataRequests", "FILTER", "fn_OwnOrAdminRow]([UserId])"),
        ("DataRequests", "BLOCK AFTER INSERT", "fn_OwnOrAdminRow]([UserId])"),
        ("DataRequests", "BLOCK BEFORE UPDATE", "fn_OwnOrAdminRow]([UserId])"),
        ("DataRequests", "BLOCK AFTER UPDATE", "fn_OwnOrAdminRow]([UserId])"),
        ("DataRequests", "BLOCK BEFORE DELETE", "fn_SystemOnly]([Id])"),
    ];

    public static IReadOnlyList<string> Up { get; } =
    [
        .. Functions,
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
        "DROP FUNCTION IF EXISTS [Security].[fn_OwnOrAdminRow];",
        "DROP FUNCTION IF EXISTS [Security].[fn_OwnRow];",
    ];

    private static string Predicate(string kind) => kind.StartsWith("FILTER", StringComparison.Ordinal) ? "FILTER PREDICATE" : "BLOCK PREDICATE";

    private static string Operation(string kind) => kind.StartsWith("BLOCK ", StringComparison.Ordinal) ? " " + kind["BLOCK ".Length..] : string.Empty;
}
