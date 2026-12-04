using System.ComponentModel.DataAnnotations;

namespace ApecShield.Application.Common.Options;

/// <summary>Server-side exam engine timing (spec §6.3).</summary>
public sealed class ExamOptions
{
    public const string SectionName = "Exam";

    /// <summary>How often the client must send a heartbeat.</summary>
    [Range(2, 30)]
    public int HeartbeatIntervalSeconds { get; set; } = 5;

    /// <summary>Default for <c>Test.HeartbeatTimeoutSeconds</c> when a test does not override it.</summary>
    [Range(10, 120)]
    public int DefaultHeartbeatTimeoutSeconds { get; set; } = 20;

    /// <summary>Network grace after the deadline for in-flight answers.</summary>
    [Range(0, 30)]
    public int DeadlineGraceSeconds { get; set; } = 5;

    /// <summary>Attempts younger than this are not checked by the heartbeat watchdog.</summary>
    [Range(5, 60)]
    public int ConnectionSetupGraceSeconds { get; set; } = 15;

    /// <summary>How often the deadline enforcer and heartbeat watchdog run.</summary>
    [Range(1, 60)]
    public int SweepIntervalSeconds { get; set; } = 5;

    /// <summary>Runs the background sweeps. Tests turn it off and call <c>IAttemptSweeper</c> directly.</summary>
    public bool BackgroundSweepsEnabled { get; set; } = true;

    /// <summary>A repeated start within this window is treated as a double submit, not as a second session.</summary>
    [Range(0, 30)]
    public int DuplicateStartWindowSeconds { get; set; } = 5;

    /// <summary>Failed access-code entries allowed per student and test in <see cref="AccessCodeWindowMinutes"/>.</summary>
    [Range(1, 50)]
    public int AccessCodeAttempts { get; set; } = 5;

    [Range(1, 120)]
    public int AccessCodeWindowMinutes { get; set; } = 10;

    /// <summary>Log-only events stored per attempt and type per minute; the rest are counted and summarised.</summary>
    [Range(1, 1000)]
    public int LogOnlyEventsPerMinute { get; set; } = 20;

    /// <summary>When a teacher grants a new attempt, the student has at least this long to start it (hours).</summary>
    public int GrantedAttemptWindowHours { get; set; } = 24;
}
