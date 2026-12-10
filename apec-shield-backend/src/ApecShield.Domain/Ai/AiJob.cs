using ApecShield.Domain.Common;

namespace ApecShield.Domain.Ai;

/// <summary>
/// An asynchronous request to the AI service; completed by an HMAC-signed callback (or the polling fallback).
/// Lifecycle: <c>Queued → Processing → Completed | Failed</c>. A dispatch that cannot reach the AI service
/// returns the job to <c>Queued</c> with an exponential back-off until <see cref="MaxDispatchAttempts"/> is reached.
/// </summary>
public sealed class AiJob : Entity
{
    public const int MaxDispatchAttempts = 5;
    public const string ServiceUnavailableCode = "AI_SERVICE_UNAVAILABLE";
    public const string PreparationFailedCode = "AI_JOB_PREPARATION_FAILED";

    private AiJob()
    {
    }

    public AiJobType Type { get; private set; }

    /// <summary>The teacher who asked for the job, or the test owner for automatic analyses.</summary>
    public Guid RequestedById { get; private set; }

    public Guid? TestId { get; private set; }

    /// <summary>What the job is about: the attempt (attempt analysis) or the test (cohort analysis). <c>null</c> for imports.</summary>
    public Guid? TargetId { get; private set; }

    /// <summary>Started by the platform rather than by a teacher; does not count towards the daily quota.</summary>
    public bool IsAutomatic { get; private set; }

    /// <summary>Language of AI-written text (the requesting teacher's UI language).</summary>
    public ContentLanguage Language { get; private set; }

    /// <summary>Units of the teacher's daily AI budget this job uses (1 per 10 questions, 1 per 5 essays).</summary>
    public int QuotaUnits { get; private set; } = 1;

    /// <summary>
    /// The request body of a JSON job, built in the teacher's own request (permissions and row-level security apply,
    /// essays already scrubbed). Erased as soon as the job is final.
    /// </summary>
    public string? RequestJson { get; private set; }

    public AiJobStatus Status { get; private set; }

    public Guid? InputFileId { get; private set; }

    /// <summary>Non-personal request parameters (import options).</summary>
    public string? ParametersJson { get; private set; }

    /// <summary>Pseudonym ref → real id mapping of the request that was sent.</summary>
    public string? PseudonymMapJson { get; private set; }

    public string? ResultJson { get; private set; }

    public string? ErrorCode { get; private set; }

    public string? ModelUsed { get; private set; }

    public int DispatchAttempts { get; private set; }

    /// <summary>Earliest time of the next dispatch after a failed one; <c>null</c> = now.</summary>
    public DateTimeOffset? NextDispatchAt { get; private set; }

    public DateTimeOffset? DispatchedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public bool IsFinal => Status is AiJobStatus.Completed or AiJobStatus.Failed;

    public static AiJob QueueImport(Guid requestedById, Guid testId, Guid inputFileId, string parametersJson,
        ContentLanguage language, DateTimeOffset now)
    {
        var job = New(AiJobType.QuestionImport, requestedById, testId, language, now);
        job.InputFileId = Guard.NotEmpty(inputFileId, "AI_JOB_INPUT_FILE_REQUIRED");
        job.ParametersJson = Guard.NotBlank(parametersJson, "AI_JOB_PARAMETERS_INVALID", DomainLimits.SmallJson);
        return job;
    }

    /// <summary>Question generation from an uploaded lecture file, into a test or (no test) a bank category.</summary>
    public static AiJob QueueGeneration(Guid requestedById, Guid? testId, Guid inputFileId, string parametersJson, int quotaUnits,
        ContentLanguage language, DateTimeOffset now)
    {
        var job = New(AiJobType.QuestionGeneration, requestedById, testId, language, now);
        job.InputFileId = Guard.NotEmpty(inputFileId, "AI_JOB_INPUT_FILE_REQUIRED");
        job.ParametersJson = Guard.NotBlank(parametersJson, "AI_JOB_PARAMETERS_INVALID", DomainLimits.SmallJson);
        job.QuotaUnits = Units(quotaUnits);
        return job;
    }

    /// <summary>A JSON job (translation, quality review, essay assist, calculated variants); call <see cref="Prepare"/> next.</summary>
    public static AiJob QueuePrepared(AiJobType type, Guid requestedById, Guid testId, Guid? targetId, int quotaUnits,
        ContentLanguage language, DateTimeOffset now, string? parametersJson = null)
    {
        Guard.That(type is AiJobType.Translation or AiJobType.QualityReview or AiJobType.EssayAssist or AiJobType.CalculatedVariants,
            "AI_JOB_TYPE_INVALID");
        var job = New(type, requestedById, testId, language, now);
        job.TargetId = targetId;
        job.QuotaUnits = Units(quotaUnits);
        job.ParametersJson = Guard.Optional(parametersJson, "AI_JOB_PARAMETERS_INVALID", DomainLimits.SmallJson);
        return job;
    }

    /// <summary>Stores the request body and its pseudonym map (built with this job's id).</summary>
    public void Prepare(string requestJson, string pseudonymMapJson)
    {
        Guard.That(Status == AiJobStatus.Queued && RequestJson is null, "AI_JOB_NOT_QUEUED", "The job is not waiting for dispatch.",
            DomainErrorKind.Conflict);
        RequestJson = Guard.NotBlank(requestJson, "AI_JOB_REQUEST_INVALID", int.MaxValue);
        PseudonymMapJson = Guard.NotBlank(pseudonymMapJson, "AI_JOB_PSEUDONYM_MAP_INVALID", int.MaxValue);
    }

    public static AiJob QueueAttemptAnalysis(Guid requestedById, Guid testId, Guid attemptId, bool automatic,
        ContentLanguage language, DateTimeOffset now)
    {
        var job = New(AiJobType.AttemptAnalysis, requestedById, testId, language, now);
        job.TargetId = Guard.NotEmpty(attemptId, "AI_JOB_TARGET_REQUIRED");
        job.IsAutomatic = automatic;
        return job;
    }

    public static AiJob QueueCohortAnalysis(Guid requestedById, Guid testId, bool automatic, ContentLanguage language,
        DateTimeOffset now)
    {
        var job = New(AiJobType.CohortAnalysis, requestedById, testId, language, now);
        job.TargetId = testId;
        job.IsAutomatic = automatic;
        return job;
    }

    public bool IsDueForDispatch(DateTimeOffset now) =>
        Status == AiJobStatus.Queued && (NextDispatchAt is null || NextDispatchAt <= now);

    /// <summary>Records the pseudonym mapping and hands the job to the AI service (before the HTTP call, so a fast callback finds it).</summary>
    public void BeginDispatch(string pseudonymMapJson, DateTimeOffset now)
    {
        Guard.That(Status == AiJobStatus.Queued, "AI_JOB_NOT_QUEUED", "The job is not waiting for dispatch.",
            DomainErrorKind.Conflict);
        PseudonymMapJson = Guard.NotBlank(pseudonymMapJson, "AI_JOB_PSEUDONYM_MAP_INVALID", int.MaxValue);
        DispatchAttempts++;
        Status = AiJobStatus.Processing;
        DispatchedAt = now;
        NextDispatchAt = null;
    }

    /// <summary>
    /// The AI service could not be reached: back to <c>Queued</c> after <paramref name="baseDelay"/> × 2^(n−1),
    /// or <c>Failed</c> with <see cref="ServiceUnavailableCode"/> after <see cref="MaxDispatchAttempts"/> tries.
    /// </summary>
    /// <returns><c>true</c> when the job is retried later.</returns>
    public bool DispatchFailed(TimeSpan baseDelay, DateTimeOffset now)
    {
        EnsureNotFinal();
        if (DispatchAttempts >= MaxDispatchAttempts)
        {
            Fail(ServiceUnavailableCode, now);
            return false;
        }

        Status = AiJobStatus.Queued;
        DispatchedAt = null;
        NextDispatchAt = now + (baseDelay * Math.Pow(2, Math.Max(0, DispatchAttempts - 1)));
        return true;
    }

    public void Complete(string resultJson, string? modelUsed, DateTimeOffset now)
    {
        EnsureNotFinal();
        ResultJson = Guard.NotBlank(resultJson, "AI_JOB_RESULT_REQUIRED", int.MaxValue);
        ModelUsed = Guard.Optional(modelUsed, "AI_JOB_MODEL_INVALID", DomainLimits.ModelName);
        RequestJson = null;
        Status = AiJobStatus.Completed;
        CompletedAt = now;
    }

    /// <summary>
    /// The request could not be built (an unexpected error before anything was sent). Counts as a dispatch attempt, so a
    /// job that can never be prepared fails with <see cref="PreparationFailedCode"/> instead of being retried forever.
    /// </summary>
    /// <returns><c>true</c> when the job is retried later.</returns>
    public bool PreparationFailed(TimeSpan baseDelay, DateTimeOffset now)
    {
        Guard.That(Status == AiJobStatus.Queued, "AI_JOB_NOT_QUEUED", "The job is not waiting for dispatch.",
            DomainErrorKind.Conflict);
        DispatchAttempts++;
        if (DispatchAttempts >= MaxDispatchAttempts)
        {
            Fail(PreparationFailedCode, now);
            return false;
        }

        NextDispatchAt = now + (baseDelay * Math.Pow(2, DispatchAttempts - 1));
        return true;
    }

    public void Fail(string errorCode, DateTimeOffset now)
    {
        EnsureNotFinal();
        ErrorCode = Guard.NotBlank(errorCode, "AI_JOB_ERROR_CODE_INVALID", DomainLimits.ErrorCode);
        RequestJson = null;
        Status = AiJobStatus.Failed;
        CompletedAt = now;
        NextDispatchAt = null;
    }

    /// <summary>The uploaded file was deleted by the retention job.</summary>
    public void ReleaseInputFile() => InputFileId = null;

    private static int Units(int units) =>
        units is >= 1 and <= DomainLimits.MaxAiQuotaUnits ? units : throw new DomainException("AI_JOB_QUOTA_UNITS_INVALID", "Invalid quota units.");

    private static AiJob New(AiJobType type, Guid requestedById, Guid? testId, ContentLanguage language, DateTimeOffset now) =>
        new()
        {
            Type = type,
            RequestedById = Guard.NotEmpty(requestedById, "AI_JOB_REQUESTER_REQUIRED"),
            TestId = testId is { } id ? Guard.NotEmpty(id, "TEST_ID_REQUIRED") : null,
            Language = language,
            Status = AiJobStatus.Queued,
            CreatedAt = now,
        };

    private void EnsureNotFinal() =>
        Guard.That(!IsFinal, "AI_JOB_ALREADY_FINISHED", "The job has already finished.", DomainErrorKind.Conflict);
}
