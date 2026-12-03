using System.ComponentModel.DataAnnotations;
using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Common.Options;

/// <summary>
/// One-time secret that allows creating the single Admin account on first start (spec §10 #15).
/// Remove it from the environment after the admin has been created.
/// </summary>
public sealed class BootstrapOptions
{
    public const string SectionName = "Bootstrap";

    /// <summary>At least 32 characters. Optional once an admin exists.</summary>
    [Sensitive]
    [MinLength(32)]
    public string? AdminSecret { get; set; }
}
