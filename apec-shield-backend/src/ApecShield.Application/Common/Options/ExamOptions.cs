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
}
