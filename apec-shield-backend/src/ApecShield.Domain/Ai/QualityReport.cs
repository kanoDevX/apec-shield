using ApecShield.Domain.Common;

namespace ApecShield.Domain.Ai;

/// <summary>
/// AI quality review of a test (F23): issues per question (ambiguity, several correct answers, answer leaks, poor item
/// statistics, …) and a short summary. Advisory only — the test is never changed automatically. Staff only.
/// </summary>
public sealed class QualityReport : Entity
{
    private QualityReport()
    {
        IssuesJson = "[]";
        Summary = string.Empty;
    }

    public Guid TestId { get; private set; }

    /// <summary>Validated issues: <c>[{questionId, code, severity, message, suggestion}]</c>.</summary>
    public string IssuesJson { get; private set; }

    public int IssueCount { get; private set; }

    public string Summary { get; private set; }

    public ContentLanguage Language { get; private set; }

    public string? ModelUsed { get; private set; }

    public Guid SourceJobId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static QualityReport Create(Guid testId, string issuesJson, int issueCount, string summary, ContentLanguage language,
        string? modelUsed, Guid sourceJobId, DateTimeOffset now) => new()
    {
        TestId = Guard.NotEmpty(testId, "TEST_ID_REQUIRED"),
        IssuesJson = Guard.NotBlank(issuesJson, "QUALITY_ISSUES_INVALID", DomainLimits.AiResultJson),
        IssueCount = issueCount >= 0 ? issueCount : throw new DomainException("QUALITY_ISSUES_INVALID", "Negative issue count."),
        Summary = Guard.NotBlank(summary, "QUALITY_SUMMARY_INVALID", DomainLimits.Description),
        Language = language,
        ModelUsed = Guard.Optional(modelUsed, "QUALITY_MODEL_INVALID", DomainLimits.ModelName),
        SourceJobId = Guard.NotEmpty(sourceJobId, "AI_JOB_ID_REQUIRED"),
        CreatedAt = now,
    };
}
