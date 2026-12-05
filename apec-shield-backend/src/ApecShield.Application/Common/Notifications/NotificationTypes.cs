namespace ApecShield.Application.Common.Notifications;

/// <summary>Event types of user notifications (F16) and the channel defaults used when a user has no preference.</summary>
public static class NotificationTypes
{
    public const string GradesPublished = "GradesPublished";
    public const string AppealCreated = "AppealCreated";
    public const string AppealResolved = "AppealResolved";
    public const string AttemptTerminated = "AttemptTerminated";
    public const string AccessRestored = "AccessRestored";
    public const string TestOpened = "TestOpened";
    public const string AiJobCompleted = "AiJobCompleted";
    public const string AccountCreated = "AccountCreated";
    public const string DataRequestCompleted = "DataRequestCompleted";

    /// <summary>Teacher "violation alerts": every recorded violation of an attempt in the teacher's modules (off by default).</summary>
    public const string ViolationAlert = "ViolationAlert";

    public static IReadOnlyList<string> All { get; } =
    [
        GradesPublished, AppealCreated, AppealResolved, AttemptTerminated, AccessRestored, TestOpened, AiJobCompleted,
        AccountCreated, DataRequestCompleted, ViolationAlert,
    ];

    public static bool IsKnown(string type) => All.Contains(type, StringComparer.Ordinal);

    /// <summary>In-app is on by default except for violation alerts; e-mail is opt-in.</summary>
    public static bool DefaultInApp(string type) => !string.Equals(type, ViolationAlert, StringComparison.Ordinal);
}
