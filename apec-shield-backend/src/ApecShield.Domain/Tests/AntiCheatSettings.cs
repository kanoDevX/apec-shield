using ApecShield.Domain.Common;

namespace ApecShield.Domain.Tests;

/// <summary>Per-test anti-cheat configuration with safe defaults (PROJECT_SPEC §6.1).</summary>
public sealed record AntiCheatSettings
{
    public ViolationMode ViolationMode { get; init; } = ViolationMode.TerminateImmediately;

    /// <summary>Warnings allowed before termination in <see cref="ViolationMode.WarnThenTerminate"/> (1–3).</summary>
    public int MaxWarnings { get; init; } = 1;

    public bool RequireFullscreen { get; init; } = true;

    /// <summary>Window blur shorter than this is logged as BriefFocusLoss. 0 = strict.</summary>
    public int BlurToleranceMs { get; init; } = 1500;

    public bool BlockClipboard { get; init; } = true;

    public bool BlockExtendedDisplay { get; init; }

    public int HeartbeatTimeoutSeconds { get; init; } = 20;

    public bool ShowViolationRulesBeforeStart { get; init; } = true;

    public static AntiCheatSettings Default { get; } = new();

    public AntiCheatSettings Validated()
    {
        Guard.That(MaxWarnings is >= 1 and <= 3, "ANTICHEAT_MAX_WARNINGS_INVALID");
        Guard.That(BlurToleranceMs is >= 0 and <= 10_000, "ANTICHEAT_BLUR_TOLERANCE_INVALID");
        Guard.That(HeartbeatTimeoutSeconds is >= 10 and <= 120, "ANTICHEAT_HEARTBEAT_TIMEOUT_INVALID");
        return this;
    }
}
