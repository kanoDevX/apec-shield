using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Sessions;

/// <summary>Stable error codes of classroom sessions (F07).</summary>
public static class SessionErrors
{
    public const string NotFoundCode = "SESSION_NOT_FOUND";
    public const string PinInvalidCode = "SESSION_PIN_INVALID";
    public const string PinAttemptsCode = "SESSION_PIN_TOO_MANY_ATTEMPTS";
    public const string JoinClosedCode = "SESSION_JOIN_CLOSED";
    public const string KickedCode = "SESSION_KICKED";
    public const string RequiredCode = "SESSION_REQUIRED";
    public const string NotStartedCode = "SESSION_NOT_STARTED";
    public const string PausedCode = "SESSION_PAUSED";
    public const string NotForPracticeCode = "SESSION_NOT_FOR_PRACTICE";
    public const string TestNotPublishedCode = "SESSION_TEST_NOT_PUBLISHED";

    public static Error NotFound { get; } = Error.NotFound(NotFoundCode);

    public static Error PinInvalid { get; } = Error.Validation(PinInvalidCode);

    public static Error PinAttempts { get; } = Error.TooManyRequests(PinAttemptsCode);

    public static Error JoinClosed { get; } = Error.Conflict(JoinClosedCode);

    public static Error Kicked { get; } = Error.Forbidden(KickedCode);

    public static Error Required { get; } = Error.Conflict(RequiredCode);

    public static Error NotStarted { get; } = Error.Conflict(NotStartedCode);

    public static Error Paused { get; } = Error.Conflict(PausedCode);

    public static Error NotForPractice { get; } = Error.Conflict(NotForPracticeCode);

    public static Error TestNotPublished { get; } = Error.Conflict(TestNotPublishedCode);
}
