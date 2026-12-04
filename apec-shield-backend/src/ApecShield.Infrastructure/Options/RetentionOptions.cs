using System.ComponentModel.DataAnnotations;

namespace ApecShield.Infrastructure.Options;

/// <summary>Data retention (backend prompt 09 §4). Section <c>Retention</c>. AI import files: <c>AiService:ImportFileRetentionHours</c>.</summary>
public sealed class RetentionOptions
{
    public const string SectionName = "Retention";

    /// <summary>Violation events and question visits are deleted this many years after they were recorded.</summary>
    [Range(1, 10)]
    public int ExamEvidenceYears { get; set; } = 3;

    /// <summary>Refresh tokens are deleted this many days after they expired (revoked or not).</summary>
    [Range(1, 365)]
    public int RefreshTokenDaysAfterExpiry { get; set; } = 30;

    /// <summary>How often the purge runs.</summary>
    [Range(1, 168)]
    public int IntervalHours { get; set; } = 24;

    /// <summary>Rows deleted per statement, so a large purge never holds long locks.</summary>
    [Range(100, 100_000)]
    public int BatchSize { get; set; } = 5_000;

    public bool BackgroundEnabled { get; set; } = true;
}
