using System.ComponentModel.DataAnnotations;

namespace ApecShield.Infrastructure.Options;

/// <summary>Where uploaded files are stored (outside the web root — spec §10 #04).</summary>
public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    /// <summary>Absolute path, or a path relative to the content root. Must not be inside <c>wwwroot</c>.</summary>
    [Required]
    public string RootPath { get; set; } = "storage";

    [Range(1, 10)]
    public int MaxImageMegabytes { get; set; } = 2;

    [Range(1, 50)]
    public int MaxAiImportMegabytes { get; set; } = 10;

    [Range(10, 10_000)]
    public int TeacherQuotaMegabytes { get; set; } = 500;
}
