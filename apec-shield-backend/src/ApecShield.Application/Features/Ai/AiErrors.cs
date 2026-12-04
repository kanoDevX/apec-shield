namespace ApecShield.Application.Features.Ai;

/// <summary>Stable error codes of the AI gateway.</summary>
public static class AiErrors
{
    public const string QuotaExceeded = "AI_QUOTA_EXCEEDED";
    public const string JobNotFound = "AI_JOB_NOT_FOUND";
    public const string ReportNotFound = "INTEGRITY_REPORT_NOT_FOUND";
    public const string TestNotEditable = "AI_IMPORT_TEST_NOT_EDITABLE";
    public const string AttemptNotFinished = "AI_ATTEMPT_NOT_FINISHED";
    public const string CohortTooSmall = "AI_COHORT_TOO_SMALL";
    public const string CallbackInvalid = "AI_CALLBACK_INVALID";
    public const string ResultInvalid = "AI_RESULT_INVALID";
    public const string SignatureInvalid = "AI_SIGNATURE_INVALID";
    public const string InputMissing = "AI_INPUT_MISSING";
    public const string RequestRejected = "AI_REQUEST_REJECTED";
    public const string JobTimedOut = "AI_JOB_TIMEOUT";
    public const string JobFailed = "AI_JOB_FAILED";
}
