using ApecShield.Domain.Common;

namespace ApecShield.Domain.Ai;

/// <summary>An asynchronous request to the AI service; completed by an HMAC-signed callback.</summary>
public sealed class AiJob : Entity
{
    private AiJob()
    {
    }

    public AiJobType Type { get; private set; }

    public Guid RequestedById { get; private set; }

    public Guid? TestId { get; private set; }

    public AiJobStatus Status { get; private set; }

    public Guid? InputFileId { get; private set; }

    public string? ResultJson { get; private set; }

    public string? ErrorCode { get; private set; }

    public string? ModelUsed { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public static AiJob Queue(AiJobType type, Guid requestedById, Guid? testId, Guid? inputFileId, DateTimeOffset now)
    {
        Guard.That(type != AiJobType.QuestionImport || inputFileId is not null, "AI_JOB_INPUT_FILE_REQUIRED");
        return new AiJob
        {
            Type = type,
            RequestedById = Guard.NotEmpty(requestedById, "AI_JOB_REQUESTER_REQUIRED"),
            TestId = testId,
            InputFileId = inputFileId,
            Status = AiJobStatus.Queued,
            CreatedAt = now,
        };
    }

    public void MarkProcessing()
    {
        EnsureNotFinal();
        Status = AiJobStatus.Processing;
    }

    public void Complete(string resultJson, string? modelUsed, DateTimeOffset now)
    {
        EnsureNotFinal();
        ResultJson = Guard.NotBlank(resultJson, "AI_JOB_RESULT_REQUIRED", int.MaxValue);
        ModelUsed = Guard.Optional(modelUsed, "AI_JOB_MODEL_INVALID", DomainLimits.ModelName);
        Status = AiJobStatus.Completed;
        CompletedAt = now;
    }

    public void Fail(string errorCode, DateTimeOffset now)
    {
        EnsureNotFinal();
        ErrorCode = Guard.NotBlank(errorCode, "AI_JOB_ERROR_CODE_INVALID", DomainLimits.ErrorCode);
        Status = AiJobStatus.Failed;
        CompletedAt = now;
    }

    public bool IsFinal => Status is AiJobStatus.Completed or AiJobStatus.Failed;

    private void EnsureNotFinal() =>
        Guard.That(!IsFinal, "AI_JOB_ALREADY_FINISHED", "The job has already finished.", DomainErrorKind.Conflict);
}
