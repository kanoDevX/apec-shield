using System.ComponentModel.DataAnnotations;

namespace ApecShield.Application.Common.Options;

/// <summary>College-wide display settings (later overridable from Admin settings).</summary>
public sealed class CollegeOptions
{
    public const string SectionName = "College";

    [Required]
    [StringLength(200, MinimumLength = 2)]
    public string Name { get; set; } = "APEC Petrotechnic Higher College";

    /// <summary>IANA time zone used for display, e.g. <c>Asia/Almaty</c>.</summary>
    [Required]
    public string TimeZone { get; set; } = "Asia/Almaty";

    /// <summary>Public address printed on credential slips, e.g. <c>https://exam.apec.edu.kz</c>.</summary>
    [Required]
    [Url]
    public string PlatformUrl { get; set; } = "https://localhost:7266";
}
