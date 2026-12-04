using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;

namespace ApecShield.Infrastructure.Exam;

/// <summary>Maps a test's anti-cheat settings to what the student is shown and the client enforces.</summary>
internal static class ExamRules
{
    /// <summary>Events a student can report from the browser. Server-detected types are never accepted from clients.</summary>
    public static readonly IReadOnlySet<ViolationType> ClientReportable = new HashSet<ViolationType>
    {
        ViolationType.TabHidden, ViolationType.WindowBlur, ViolationType.FullscreenExit, ViolationType.PageUnload,
        ViolationType.ExtendedDisplay, ViolationType.BlockedShortcut, ViolationType.ClipboardAttempt,
        ViolationType.DevToolsSuspected, ViolationType.BriefFocusLoss,
    };

    private static readonly ViolationType[] Shown =
    [
        ViolationType.TabHidden, ViolationType.WindowBlur, ViolationType.FullscreenExit, ViolationType.PageUnload,
        ViolationType.MultipleSessions, ViolationType.HeartbeatLost, ViolationType.ClientTampering, ViolationType.ExtendedDisplay,
    ];

    /// <summary>The rules of a test; a practice test has no lockdown and no ending actions (F10).</summary>
    public static ExamRulesDto ToDto(Test test, int heartbeatIntervalSeconds)
    {
        ArgumentNullException.ThrowIfNull(test);
        if (!test.IsPractice)
        {
            return ToDto(test.AntiCheat, heartbeatIntervalSeconds) with { Kind = test.Kind };
        }

        var relaxed = TestKindPreset.For(TestKind.Practice).AntiCheat with
        {
            HeartbeatTimeoutSeconds = test.AntiCheat.HeartbeatTimeoutSeconds,
        };
        return ToDto(relaxed, heartbeatIntervalSeconds) with { EndingActions = [], Kind = TestKind.Practice };
    }

    public static ExamRulesDto ToDto(AntiCheatSettings rules, int heartbeatIntervalSeconds)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new ExamRulesDto(
            rules.ViolationMode,
            rules.MaxWarnings,
            rules.RequireFullscreen,
            rules.BlurToleranceMs,
            rules.BlockClipboard,
            rules.BlockExtendedDisplay,
            rules.HeartbeatTimeoutSeconds,
            heartbeatIntervalSeconds,
            rules.ShowViolationRulesBeforeStart,
            Shown.Where(t => IsEnding(t, rules)).ToList());
    }

    /// <summary>Whether <paramref name="type"/> ends the attempt (or costs a warning) under these settings.</summary>
    public static bool IsEnding(ViolationType type, AntiCheatSettings rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (type == ViolationType.FullscreenExit && !rules.RequireFullscreen)
        {
            return false;
        }

        return ViolationRules.IsTerminating(type, rules.BlockExtendedDisplay);
    }
}
