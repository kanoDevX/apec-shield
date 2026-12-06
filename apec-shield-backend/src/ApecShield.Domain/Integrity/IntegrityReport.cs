using ApecShield.Domain.Common;

namespace ApecShield.Domain.Integrity;

/// <summary>Advisory AI integrity analysis of one attempt or a whole test cohort. Never shown to students.</summary>
public sealed class IntegrityReport : Entity
{
    private IntegrityReport()
    {
        SignalsJson = "[]";
        SummaryText = string.Empty;
    }

    public Guid? AttemptId { get; private set; }

    public Guid TestId { get; private set; }

    public IntegrityReportKind Kind { get; private set; }

    public int RiskScore { get; private set; }

    public RiskLevel RiskLevel { get; private set; }

    public string SignalsJson { get; private set; }

    [PersonalData(Purpose = "Exam integrity: AI summary of recorded events for the teacher (a hint, not proof)", Retention = "Retention.ExamEvidenceYears (default 3 years)")]
    public string SummaryText { get; private set; }

    public ContentLanguage Language { get; private set; }

    public string? ModelUsed { get; private set; }

    public DateTimeOffset GeneratedAt { get; private set; }

    public TeacherVerdict TeacherVerdict { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    /// <summary>The reviewing teacher's note (staff only).</summary>
    public string? TeacherNote { get; private set; }

    /// <summary>The AI job whose result produced this report (one report per job and attempt).</summary>
    public Guid? SourceJobId { get; private set; }

    public static IntegrityReport Create(Guid testId, Guid? attemptId, IntegrityReportKind kind, int riskScore,
        string signalsJson, string summaryText, ContentLanguage language, string? modelUsed, DateTimeOffset now)
    {
        Guard.That(riskScore is >= 0 and <= 100, "INTEGRITY_RISK_SCORE_INVALID");
        Guard.That(kind == IntegrityReportKind.Cohort || attemptId is not null, "INTEGRITY_ATTEMPT_REQUIRED");
        return new IntegrityReport
        {
            TestId = Guard.NotEmpty(testId, "TEST_ID_REQUIRED"),
            AttemptId = attemptId,
            Kind = kind,
            RiskScore = riskScore,
            RiskLevel = LevelFor(riskScore),
            SignalsJson = Guard.NotBlank(signalsJson, "INTEGRITY_SIGNALS_INVALID", 64_000),
            SummaryText = Guard.NotBlank(summaryText, "INTEGRITY_SUMMARY_INVALID", DomainLimits.Description),
            Language = language,
            ModelUsed = Guard.Optional(modelUsed, "INTEGRITY_MODEL_INVALID", DomainLimits.ModelName),
            GeneratedAt = now,
        };
    }

    public static RiskLevel LevelFor(int riskScore) => riskScore switch
    {
        >= 70 => RiskLevel.High,
        >= 40 => RiskLevel.Medium,
        _ => RiskLevel.Low,
    };

    /// <summary>Records which AI job produced the report.</summary>
    public IntegrityReport FromJob(Guid jobId)
    {
        SourceJobId = Guard.NotEmpty(jobId, "AI_JOB_ID_REQUIRED");
        return this;
    }

    public void Review(TeacherVerdict verdict, DateTimeOffset now, string? note = null)
    {
        TeacherVerdict = verdict;
        ReviewedAt = verdict == TeacherVerdict.None ? null : now;
        TeacherNote = Guard.Optional(note, "INTEGRITY_NOTE_INVALID", DomainLimits.TeacherComment);
    }
}
