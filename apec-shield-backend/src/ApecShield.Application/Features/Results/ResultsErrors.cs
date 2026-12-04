using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Results;

/// <summary>Stable error codes of teacher results and live controls.</summary>
public static class ResultsErrors
{
    public const string TestNotFoundCode = "TEST_NOT_FOUND";
    public const string AttemptNotFoundCode = "ATTEMPT_NOT_FOUND";
    public const string RestoreNotAllowedCode = "RESTORE_NOT_ALLOWED";
    public const string RestoreTestClosedCode = "RESTORE_TEST_CLOSED";
    public const string AttemptNotActiveCode = "ATTEMPT_NOT_ACTIVE";
    public const string AttemptNotFinishedCode = "ATTEMPT_NOT_FINISHED";
    public const string GradeQuestionUnknownCode = "GRADE_QUESTION_UNKNOWN";
    public const string GradePointsInvalidCode = "GRADE_POINTS_INVALID";
    public const string IntegrityReportMissingCode = "INTEGRITY_REPORT_MISSING";

    public static Error TestNotFound { get; } = Error.NotFound(TestNotFoundCode);

    /// <summary>Missing and "another teacher's" are indistinguishable (404).</summary>
    public static Error AttemptNotFound { get; } = Error.NotFound(AttemptNotFoundCode);

    public static Error RestoreNotAllowed { get; } = Error.Conflict(RestoreNotAllowedCode);

    public static Error RestoreTestClosed { get; } = Error.Conflict(RestoreTestClosedCode,
        "A new attempt can be granted only while the test is published.");

    public static Error AttemptNotActive { get; } = Error.Conflict(AttemptNotActiveCode);

    public static Error AttemptNotFinished { get; } = Error.Conflict(AttemptNotFinishedCode);

    public static Error GradeQuestionUnknown { get; } = Error.Validation(GradeQuestionUnknownCode);

    public static Error GradePointsInvalid { get; } = Error.Validation(GradePointsInvalidCode);

    public static Error IntegrityReportMissing { get; } = Error.Conflict(IntegrityReportMissingCode,
        "The integrity analysis of this attempt is not available yet.");
}
