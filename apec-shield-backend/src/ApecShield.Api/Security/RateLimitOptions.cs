using System.ComponentModel.DataAnnotations;

namespace ApecShield.Api.Security;

/// <summary>Request budgets (spec §10 #07, backend prompt 08 §3). Section <c>RateLimits</c>. Per minute unless named otherwise.</summary>
internal sealed class RateLimitOptions
{
    public const string SectionName = "RateLimits";

    /// <summary>Login attempts per client IP (the per IP + user name limit of 5 is in <c>LoginThrottle</c>).</summary>
    [Range(1, 100_000)]
    public int LoginPerIp { get; set; } = 20;

    /// <summary>MFA code attempts per pending login or user.</summary>
    [Range(1, 100_000)]
    public int Mfa { get; set; } = 5;

    /// <summary>Bootstrap attempts per client IP and hour.</summary>
    [Range(1, 100_000)]
    public int SetupPerHour { get; set; } = 3;

    /// <summary>General API budget per user (or per IP when anonymous).</summary>
    [Range(1, 1_000_000)]
    public int Api { get; set; } = 120;

    /// <summary>Answer auto-saves per attempt.</summary>
    [Range(1, 100_000)]
    public int ExamAnswers { get; set; } = 60;

    /// <summary>Client-reported violations per attempt.</summary>
    [Range(1, 100_000)]
    public int ExamViolations { get; set; } = 30;

    /// <summary>File uploads (question images, bulk imports) per user.</summary>
    [Range(1, 100_000)]
    public int Uploads { get; set; } = 10;

    /// <summary>AI requests (imports, on-demand analyses) per teacher; the daily quota is separate.</summary>
    [Range(1, 10_000)]
    public int Ai { get; set; } = 10;

    /// <summary>Exports and printable documents per user.</summary>
    [Range(1, 10_000)]
    public int Exports { get; set; } = 5;

    /// <summary>Anonymous QR checks of issued documents per client IP.</summary>
    [Range(1, 10_000)]
    public int DocumentVerify { get; set; } = 30;

    /// <summary>Anonymous reads of the privacy notice and business details per client IP.</summary>
    [Range(1, 10_000)]
    public int PublicInfo { get; set; } = 60;
}
