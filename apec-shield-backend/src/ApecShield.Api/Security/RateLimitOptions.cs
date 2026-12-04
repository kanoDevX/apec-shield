using System.ComponentModel.DataAnnotations;

namespace ApecShield.Api.Security;

/// <summary>Request budgets per minute (spec §10 #07). Section <c>RateLimits</c>.</summary>
internal sealed class RateLimitOptions
{
    public const string SectionName = "RateLimits";

    /// <summary>Login attempts per client IP (the per IP + user name limit of 5 is in <c>LoginThrottle</c>).</summary>
    [Range(1, 100_000)]
    public int LoginPerIp { get; set; } = 20;

    /// <summary>MFA code attempts per pending login or user.</summary>
    [Range(1, 100_000)]
    public int Mfa { get; set; } = 5;

    /// <summary>Bootstrap attempts per client IP.</summary>
    [Range(1, 100_000)]
    public int Setup { get; set; } = 5;

    /// <summary>General API budget per user (or per IP when anonymous).</summary>
    [Range(1, 1_000_000)]
    public int Api { get; set; } = 120;

    /// <summary>Answer auto-saves per student.</summary>
    [Range(1, 100_000)]
    public int ExamAnswers { get; set; } = 60;

    /// <summary>AI requests (imports, on-demand analyses) per teacher; the daily quota is separate.</summary>
    [Range(1, 10_000)]
    public int Ai { get; set; } = 10;
}
