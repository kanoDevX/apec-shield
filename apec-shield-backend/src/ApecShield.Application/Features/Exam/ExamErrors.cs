using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Exam;

/// <summary>Stable error codes of the exam engine (clients translate them).</summary>
public static class ExamErrors
{
    public const string TestNotAvailableCode = "TEST_NOT_AVAILABLE";
    public const string NotAssignedCode = "NOT_ASSIGNED";
    public const string NoAttemptsLeftCode = "NO_ATTEMPTS_LEFT";
    public const string AccessCodeInvalidCode = "ACCESS_CODE_INVALID";
    public const string AccessCodeAttemptsCode = "ACCESS_CODE_TOO_MANY_ATTEMPTS";
    public const string AttemptAlreadyActiveCode = "ATTEMPT_ALREADY_ACTIVE";
    public const string AttemptNotFoundCode = "ATTEMPT_NOT_FOUND";
    public const string SessionInvalidCode = "EXAM_SESSION_INVALID";
    public const string NotInProgressCode = "ATTEMPT_NOT_IN_PROGRESS";
    public const string DeadlinePassedCode = "ATTEMPT_DEADLINE_PASSED";
    public const string PositionInvalidCode = "ATTEMPT_POSITION_INVALID";
    public const string NavigationNotAllowedCode = "NAVIGATION_NOT_ALLOWED";
    public const string QuestionTimeExpiredCode = "QUESTION_TIME_EXPIRED";
    public const string AnswerRequiredCode = "ANSWER_REQUIRED";
    public const string AnswerOptionUnknownCode = "ANSWER_OPTION_UNKNOWN";
    public const string ViolationTypeUnknownCode = "VIOLATION_TYPE_UNKNOWN";
    public const string BeaconRejectedCode = "BEACON_REJECTED";
    public const string ExtendedDisplayBlockedCode = "EXTENDED_DISPLAY_NOT_ALLOWED";
    public const string NetworkNotAllowedCode = "NETWORK_NOT_ALLOWED";
    public const string AttemptPausedCode = "ATTEMPT_PAUSED";
    public const string PracticeAnswerFinalCode = "PRACTICE_ANSWER_FINAL";

    public static Error TestNotAvailable { get; } = Error.Conflict(TestNotAvailableCode);

    /// <summary>Not assigned and "does not exist" are indistinguishable for the student (404).</summary>
    public static Error NotAssigned { get; } = Error.NotFound(NotAssignedCode);

    public static Error NoAttemptsLeft { get; } = Error.Conflict(NoAttemptsLeftCode);

    public static Error AccessCodeInvalid { get; } = Error.Validation(AccessCodeInvalidCode);

    public static Error AccessCodeAttempts { get; } = Error.TooManyRequests(AccessCodeAttemptsCode);

    public static Error AttemptAlreadyActive { get; } = Error.Conflict(AttemptAlreadyActiveCode);

    public static Error AttemptNotFound { get; } = Error.NotFound(AttemptNotFoundCode);

    public static Error SessionInvalid { get; } = Error.Forbidden(SessionInvalidCode);

    public static Error NotInProgress { get; } = Error.Conflict(NotInProgressCode);

    public static Error DeadlinePassed { get; } = Error.Conflict(DeadlinePassedCode);

    public static Error PositionInvalid { get; } = Error.NotFound(PositionInvalidCode);

    public static Error NavigationNotAllowed { get; } = Error.Conflict(NavigationNotAllowedCode);

    public static Error QuestionTimeExpired { get; } = Error.Conflict(QuestionTimeExpiredCode);

    public static Error AnswerRequired { get; } = Error.Validation(AnswerRequiredCode);

    public static Error AnswerOptionUnknown { get; } = Error.Validation(AnswerOptionUnknownCode);

    public static Error ViolationTypeUnknown { get; } = Error.Validation(ViolationTypeUnknownCode);

    public static Error BeaconRejected { get; } = Error.Forbidden(BeaconRejectedCode);

    public static Error ExtendedDisplayBlocked { get; } = Error.Conflict(ExtendedDisplayBlockedCode);

    /// <summary>The client address is outside every network the test allows (F08).</summary>
    public static Error NetworkNotAllowed { get; } = Error.Forbidden(NetworkNotAllowedCode);

    /// <summary>The classroom session is paused: questions are hidden and answers refused (F07).</summary>
    public static Error AttemptPaused { get; } = Error.Conflict(AttemptPausedCode);

    /// <summary>A practice answer is final once its feedback was shown (F10).</summary>
    public static Error PracticeAnswerFinal { get; } = Error.Conflict(PracticeAnswerFinalCode);
}
