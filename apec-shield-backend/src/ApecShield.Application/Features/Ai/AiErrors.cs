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
    // AI assist features
    public const string QuotaInsufficient = "AI_QUOTA_INSUFFICIENT";
    public const string TargetNotFound = "AI_TARGET_NOT_FOUND";
    public const string QuestionNotFound = "AI_QUESTION_NOT_FOUND";
    public const string QuestionsMixedTests = "AI_QUESTIONS_MIXED_TESTS";
    public const string NothingToTranslate = "AI_NOTHING_TO_TRANSLATE";
    public const string SameLanguage = "AI_TRANSLATION_SAME_LANGUAGE";
    public const string NotEssay = "AI_QUESTION_NOT_ESSAY";
    public const string NoEssays = "AI_NO_ESSAYS";
    public const string TooManyEssays = "AI_TOO_MANY_ESSAYS";
    public const string NotNumeric = "AI_QUESTION_NOT_NUMERIC";
    public const string NoQuestions = "AI_TEST_HAS_NO_QUESTIONS";
    public const string JobNotReady = "AI_JOB_NOT_READY";
    public const string JobTypeMismatch = "AI_JOB_TYPE_MISMATCH";
    public const string QualityReportNotFound = "QUALITY_REPORT_NOT_FOUND";
    public const string SuggestionNotFound = "ESSAY_SUGGESTION_NOT_FOUND";
}
